/*
 * CHANGE LOG - keep only last 5 threads
 * 
 * RESSOURCES
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Marshals;
using Uia.DriverServer.Marshals.Models;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain
{
    /// <summary>
    /// Implements the IActionsRepository interface to handle sending actions to the system.
    /// </summary>
    /// <param name="inputDispatcher">The dispatcher that sends keyboard and mouse input.</param>
    public class ActionsRepository(InputDispatcher inputDispatcher) : IActionsRepository
    {
        // Remembers the keys and buttons each session holds between requests. An entry lives as long as its session,
        // and every access runs inside the exclusive section of the dispatcher.
        private static readonly ConditionalWeakTable<UiaSessionResponseModel, List<Input>> HeldInputs = [];

        // Sends the keyboard and mouse input; tests replace it, so they never press a key of the computer.
        private readonly InputDispatcher _inputDispatcher = inputDispatcher;

        /// <summary>
        /// Initializes a new instance of the <see cref="ActionsRepository"/> class that controls the real keyboard
        /// and mouse.
        /// </summary>
        public ActionsRepository()
            : this(InputDispatcher.Default)
        { }

        /// <inheritdoc />
        public void ResetActions(UiaSessionResponseModel session)
        {
            // Wait until no other request uses the keyboard, because a sequence that still runs can hold more keys.
            InputDispatcher.InvokeExclusive(() => _inputDispatcher.ResetHeldInputs(HeldInputs.GetOrCreateValue(session)));
        }

        /// <inheritdoc />
        public void SendActions(UiaSessionResponseModel session, ActionsModel actionsModel)
        {
            // Prepare every action before the first one runs, so a rejected request presses and moves nothing.
            var sources = (actionsModel?.Actions ?? throw NewMissingValueException(name: "actions"))
                .Select(i => NewSteps(instance: this, session, source: i))
                .ToArray();

            // The longest source decides how many ticks the request has.
            var ticks = sources
                .Select(i => i.Length)
                .DefaultIfEmpty(0)
                .Max();

            // Keep other requests out until the last tick, so their keys never mix with this sequence.
            InputDispatcher.InvokeExclusive(() =>
            {
                for (var tick = 0; tick < ticks; tick++)
                {
                    // Take the action of each source for this tick; a source that already ended takes no part.
                    var steps = sources
                        .Where(i => tick < i.Length)
                        .Select(i => i[tick])
                        .ToArray();

                    // Run the actions of the tick in the order of their sources.
                    foreach (var (invoke, _) in steps)
                    {
                        invoke?.Invoke();
                    }

                    // The tick lasts as long as its longest pause, which all sources share.
                    _inputDispatcher.Wait(steps.Max(i => i.Duration));
                }
            });
        }

        /// <summary>
        /// Converts a W3C pointer button into the User32 mouse event that presses or releases it.
        /// </summary>
        /// <param name="button">The W3C pointer button: 0 for left, 1 for middle, and 2 for right.</param>
        /// <param name="isPress"><see langword="true"/> for the press; <see langword="false"/> for the release.</param>
        /// <returns>The User32 mouse event for the button and the transition.</returns>
        /// <remarks>
        /// Any other button, such as back (3) or forward (4), maps to the left button, as the driver always did, so
        /// existing clients keep their behavior. The method is internal so unit tests can verify the mapping.
        /// </remarks>
        internal static MouseEvent ConvertToMouseEvent(int button, bool isPress) => button switch
        {
            1 => isPress ? MouseEvent.MiddleDown : MouseEvent.MiddleUp,
            2 => isPress ? MouseEvent.RightDown : MouseEvent.RightUp,
            _ => isPress ? MouseEvent.LeftDown : MouseEvent.LeftUp
        };

        // Reads the pointer button of an action.
        private static int GetButton(Dictionary<string, object> action)
        {
            // Read the button number; the name of the button is not part of the W3C format.
            var value = GetValue(action, name: "button");
            if (int.TryParse(value, out var button))
            {
                return button;
            }

            var message = $"The pointer button '{value}' is not a number.";
            throw new InvalidInputException(message);
        }

        // Reads one optional coordinate of a pointer move; a missing one adds no distance.
        private static int GetCoordinate(Dictionary<string, object> action, string name)
        {
            // Keep the start point of this axis when the action does not name it.
            if (!action.TryGetValue(name, out var value) || value == null)
            {
                return 0;
            }

            // Accept whole pixels only, because Windows places the pointer on a pixel.
            if (int.TryParse($"{value}", out var coordinate))
            {
                return coordinate;
            }

            var message = $"The pointer coordinate '{name}' has the value '{value}'. Use a whole number of pixels.";
            throw new InvalidInputException(message);
        }

        // Reads the duration of a pause in milliseconds; a pause without one only fills its tick.
        private static int GetDuration(Dictionary<string, object> action)
        {
            // A pause without a duration is valid and keeps its source aligned with the other sources.
            if (!action.TryGetValue("duration", out var value) || value == null)
            {
                return 0;
            }

            // Accept any length of time, but no negative one.
            if (int.TryParse($"{value}", out var duration) && duration >= 0)
            {
                return duration;
            }

            var message = $"The pause duration '{value}' is not supported. Use a number of milliseconds from 0.";
            throw new InvalidInputException(message);
        }

        // Finds the element that a pointer move starts from.
        private static UiaElementModel GetElement(UiaSessionResponseModel session, string id)
        {
            var message = $"The element '{id}' of the pointer origin is not known in this session.";

            return session.GetElement(id) ?? throw new InvalidInputException(message);
        }

        // Reads the identifier of the element that a pointer move starts from.
        private static string GetElementId(string origin)
        {
            const string message = "The pointer origin is not supported. Use viewport, pointer, or an element reference.";

            // An element reference is an object with one value, the identifier of the element.
            try
            {
                var reference = JsonSerializer.Deserialize<Dictionary<string, string>>(origin);

                return reference?.Values.FirstOrDefault() ?? throw new InvalidInputException(message);
            }
            catch (JsonException e)
            {
                throw new InvalidInputException(message, innerException: e);
            }
        }

        // Reads a required text value of an action, such as its type or its key.
        private static string GetValue(Dictionary<string, object> action, string name)
        {
            return action.TryGetValue(name, out var value) && value != null
                ? $"{value}"
                : throw NewMissingValueException(name);
        }

        // Moves the pointer to the place that a checked move names.
        private static void MovePointer(PointerMove move)
        {
            // Start from the corner of the screen unless the move names another place.
            var (x, y) = (move.X, move.Y);

            // Start from the present position for a relative move.
            if (move.IsRelative)
            {
                var location = User32.GetPhysicalCursorPosition();
                x += location.x;
                y += location.y;
            }

            // Start from the element for a move that names one, after giving it the focus.
            if (move.Element != null)
            {
                SetFocus(move.Element);

                var clickablePoint = move.Element.GetClickablePoint();
                x += clickablePoint.X;
                y += clickablePoint.Y;
            }

            User32.SetPhysicalCursorPosition(x, y);

            return;

            // Focuses an element that accepts the focus.
            static void SetFocus(UiaElementModel elementModel)
            {
                // Leave an element alone that cannot have the focus.
                if (elementModel.UIAutomationElement?.CurrentIsKeyboardFocusable != 1)
                {
                    return;
                }

                // Go on without the focus when the element refuses it, because the move itself does not need it.
                try
                {
                    elementModel.UIAutomationElement.SetFocus();
                }
                catch (Exception e)
                {
                    Debug.WriteLine($"The element did not take the focus: {e.Message}");
                }
            }
        }

        // Creates the error for an action that misses a required value.
        private static InvalidInputException NewMissingValueException(string name)
        {
            return new InvalidInputException($"The required value '{name}' is missing from the actions request.");
        }

        // Checks a pointer move before anything runs and keeps its values.
        private static PointerMove NewPointerMove(
            UiaSessionResponseModel session,
            Dictionary<string, object> action
        )
        {
            // The viewport is the start point of the W3C format when the action names none.
            var origin = action.TryGetValue("origin", out var value) && value != null
                ? $"{value}"
                : "viewport";
            var isRelative = origin.Equals("pointer");
            var isElement = !isRelative && !origin.Equals("viewport");

            // Find the element now, because an unknown one must not fail in the middle of the request.
            var element = isElement
                ? GetElement(session, id: GetElementId(origin))
                : null;

            return new PointerMove(
                Element: element,
                IsRelative: isRelative,
                X: GetCoordinate(action, name: "x"),
                Y: GetCoordinate(action, name: "y")
            );
        }

        // Checks one action and returns what it does in its tick and how long the tick lasts at least.
        // Nothing runs here. The pointer position is read later, because an earlier action can move the pointer.
        private static (Action Invoke, int Duration) NewStep(
            ActionsRepository instance,
            UiaSessionResponseModel session,
            Dictionary<string, object> action
        )
        {
            // Stop at an empty entry before its values are read.
            if (action == null)
            {
                throw NewMissingValueException(name: "type");
            }

            // Keep what the steps need, because they run after all actions are checked.
            var context = new StepContext(Repository: instance, session, action);

            // Read the type without letter case, as the driver always did.
            var type = GetValue(action, name: "type");
            var message = $"The action type '{type}' is not supported. " +
                "Use keyDown, keyUp, pause, pointerDown, pointerMove, or pointerUp.";

            return type.ToUpperInvariant() switch
            {
                "KEYDOWN" => (Invoke: NewKeyStep(context, isPress: true), Duration: 0),
                "KEYUP" => (Invoke: NewKeyStep(context, isPress: false), Duration: 0),
                "PAUSE" => (Invoke: null, Duration: GetDuration(action)),
                "POINTERDOWN" => (Invoke: NewButtonStep(context, isPress: true), Duration: 0),
                "POINTERMOVE" => (Invoke: NewMoveStep(context), Duration: 0),
                "POINTERUP" => (Invoke: NewButtonStep(context, isPress: false), Duration: 0),
                _ => throw new InvalidInputException(message)
            };

            // Prepares the press or the release of a mouse button at the place the pointer has by then.
            static Action NewButtonStep(StepContext context, bool isPress)
            {
                var mouseEvent = ConvertToMouseEvent(button: GetButton(context.Action), isPress);

                return () =>
                {
                    var point = User32.GetPhysicalCursorPosition();
                    var input = context.Session.NewMouseInput(mouseEvent, x: point.x, y: point.y);
                    SendInputs(context.Repository, context.Session, inputs: [input]);
                };
            }

            // Prepares the press or the release of a key in the keyboard layout of the session.
            static Action NewKeyStep(StepContext context, bool isPress)
            {
                var key = GetValue(context.Action, name: "value");
                var layout = context.Session.KeyboardLayout;
                var stroke = KeyResolver.NewCharacterStroke(key, layout);
                var inputs = isPress
                    ? stroke.Down
                    : stroke.Up;

                return () => SendInputs(context.Repository, context.Session, inputs);
            }

            // Prepares a pointer move, so a wrong coordinate or origin is rejected before the first tick.
            static Action NewMoveStep(StepContext context)
            {
                var move = NewPointerMove(context.Session, context.Action);

                return () => MovePointer(move);
            }
        }

        // Checks all actions of one input source, such as the keyboard or the mouse.
        private static (Action Invoke, int Duration)[] NewSteps(
            ActionsRepository instance,
            UiaSessionResponseModel session,
            ActionsModel.ActionModel source
        )
        {
            // Reject an empty entry; a source without actions is valid and takes no part.
            var actions = source == null
                ? throw NewMissingValueException(name: "actions")
                : source.Actions ?? [];

            return [.. actions.Select(i => NewStep(instance, session, action: i))];
        }

        // Sends the inputs of one action and remembers what they leave pressed.
        private static void SendInputs(
            ActionsRepository instance,
            UiaSessionResponseModel session,
            Input[] inputs
        )
        {
            // Record the held keys of the session, so a later request can release them.
            instance._inputDispatcher.Send(inputs, HeldInputs.GetOrCreateValue(session));

            // Give the application a moment to read the input before the next one, as between typed keys.
            instance._inputDispatcher.Wait(InputDispatcher.HoldTimeMilliseconds);
        }

        // Holds the checked values of one pointer move until its tick runs.
        private sealed record PointerMove(UiaElementModel Element, bool IsRelative, int X, int Y);

        // Holds what one action needs when its tick runs.
        private sealed record StepContext(
            ActionsRepository Repository,
            UiaSessionResponseModel Session,
            Dictionary<string, object> Action
        );
    }
}
