/*
 * CHANGE LOG - keep only last 5 threads
 * 
 * RESSOURCES
 */
using System;
using System.Collections.Generic;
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
        /// <summary>
        /// Initializes a new instance of the <see cref="ActionsRepository"/> class that controls the real keyboard
        /// and mouse.
        /// </summary>
        public ActionsRepository()
            : this(InputDispatcher.Default)
        { }

        // Remembers the keys and buttons each session holds between requests. An entry lives as long as its session,
        // and every access runs inside the exclusive section of the dispatcher.
        private static readonly ConditionalWeakTable<UiaSessionResponseModel, List<Input>> s_heldInputs = [];

        // Sends the keyboard and mouse input; tests replace it, so they never press a key of the computer.
        private readonly InputDispatcher _inputDispatcher = inputDispatcher;

        /// <inheritdoc />
        public void ResetActions(UiaSessionResponseModel session)
        {
            InputDispatcher.InvokeExclusive(() => _inputDispatcher.ResetHeldInputs(s_heldInputs.GetOrCreateValue(session)));
        }

        /// <inheritdoc />
        public void SendActions(UiaSessionResponseModel session, ActionsModel actionsModel)
        {
            // Prepare every action before the first one runs, so a rejected request presses and moves nothing.
            var sources = (actionsModel?.Actions ?? throw NewMissingValueException(name: "actions"))
                .Select(i => (i.Actions ?? []).Select(action => NewStep(session, action)).ToArray())
                .ToArray();
            var ticks = sources.Select(i => i.Length).DefaultIfEmpty(0).Max();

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
                    foreach (var step in steps)
                    {
                        step.Invoke?.Invoke();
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

        // Reads a required text value of an action, such as its type or its key.
        private static string GetValue(Dictionary<string, object> action, string name)
        {
            return action.TryGetValue(name, out var value) && value != null
                ? $"{value}"
                : throw NewMissingValueException(name);
        }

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

        // Creates the error for an action that misses a required value.
        private static InvalidInputException NewMissingValueException(string name)
        {
            return new InvalidInputException($"The required value '{name}' is missing from the actions request.");
        }

        // Moves the cursor to the specified coordinates.
        private static void MovePointer(
            UiaSessionResponseModel session,
            Dictionary<string, object> action
        )
        {
            // Determines the new point coordinates based on the origin and the action.
            static (int X, int Y) NewPoint(
                string origin,
                UiaSessionResponseModel session,
                Dictionary<string, object> action
            )
            {
                // Check if the origin is an element identifier
                var isElement = !origin.Equals("pointer") && !origin.Equals("viewport");

                // Try to get the X coordinate from the action, default to 0 if not found
                var x = action.TryGetValue("x", out object xValue)
                    ? int.Parse($"{xValue}")
                    : int.Parse("0");

                // Try to get the Y coordinate from the action, default to 0 if not found
                var y = action.TryGetValue("y", out object yValue)
                    ? int.Parse($"{yValue}")
                    : int.Parse("0");

                if (!isElement)
                {
                    // Return the coordinates as a tuple
                    return (x, y);
                }

                // Deserialize the origin string to get the element identifier
                var elementData = JsonSerializer.Deserialize<Dictionary<string, string>>(origin);
                var element = elementData.First().Value;

                // Get the element model from the session using the element identifier
                var elementModel = session.GetElement(element);

                // Check if the element can have focus
                var canHaveFocus = elementModel.UIAutomationElement?.CurrentIsKeyboardFocusable == 1;

                // Set focus to the element if it can have focus
                if (canHaveFocus)
                {
                    try
                    {
                        elementModel.UIAutomationElement.SetFocus();
                    }
                    catch
                    {
                        // Silently ignore any exceptions
                    }
                }

                // Get the clickable point of the element
                var clickablePoint = elementModel.GetClickablePoint();

                // Set the coordinates to the clickable point of the element
                x = clickablePoint.X + x;
                y = clickablePoint.Y + y;

                // Return the coordinates as a tuple
                return (x, y);
            }

            // Get the origin value from the action, default to an empty string if not found
            var origin = action.TryGetValue("origin", out object originValue)
                ? $"{originValue}"
                : string.Empty;

            // Get the new coordinates based on the origin and the action
            var (x, y) = NewPoint(origin, session, action);

            // If the origin is "pointer", adjust the coordinates relative to the current cursor position
            if (origin.Equals("pointer"))
            {
                // Get the current physical cursor position
                var location = User32.GetPhysicalCursorPosition();

                // Adjust the new coordinates based on the current cursor position
                x += location.x;
                y += location.y;
            }

            // Set the physical cursor position to the new coordinates
            User32.SetPhysicalCursorPosition(x, y);
        }

        // Checks one action and returns what it does in its tick and how long the tick lasts at least.
        // Nothing runs here. The pointer position is read later, because an earlier action can move the pointer.
        private (Action Invoke, int Duration) NewStep(
            UiaSessionResponseModel session,
            Dictionary<string, object> action
        )
        {
            // Read the type without letter case, as the driver always did.
            var type = GetValue(action, name: "type");

            return type.ToUpperInvariant() switch
            {
                "KEYDOWN" => (Invoke: NewKeyStep(isPress: true), Duration: 0),
                "KEYUP" => (Invoke: NewKeyStep(isPress: false), Duration: 0),
                "PAUSE" => (Invoke: null, Duration: GetDuration(action)),
                "POINTERDOWN" => (Invoke: NewButtonStep(isPress: true), Duration: 0),
                "POINTERMOVE" => (Invoke: () => MovePointer(session, action), Duration: 0),
                "POINTERUP" => (Invoke: NewButtonStep(isPress: false), Duration: 0),
                _ => throw new InvalidInputException(message: $"The action type '{type}' is not supported. " +
                    "Use keyDown, keyUp, pause, pointerDown, pointerMove, or pointerUp.")
            };

            // Prepares the press or the release of a mouse button at the place the pointer has by then.
            Action NewButtonStep(bool isPress)
            {
                var mouseEvent = ConvertToMouseEvent(GetButton(action), isPress);

                return () =>
                {
                    var point = User32.GetPhysicalCursorPosition();
                    SendInputs(session, [session.NewMouseInput(mouseEvent, point.x, point.y)]);
                };
            }

            // Prepares the press or the release of a key in the keyboard layout of the session.
            Action NewKeyStep(bool isPress)
            {
                var key = GetValue(action, name: "value");
                var stroke = KeyResolver.NewCharacterStroke(key, session.KeyboardLayout);
                var inputs = isPress
                    ? stroke.Down
                    : stroke.Up;

                return () => SendInputs(session, inputs);
            }
        }

        // Sends the inputs of one action and remembers what they leave pressed.
        private void SendInputs(UiaSessionResponseModel session, Input[] inputs)
        {
            _inputDispatcher.Send(inputs, s_heldInputs.GetOrCreateValue(session));

            // Give the application a moment to read the input before the next one, as between typed keys.
            _inputDispatcher.Wait(InputDispatcher.HoldTime);
        }
    }
}
