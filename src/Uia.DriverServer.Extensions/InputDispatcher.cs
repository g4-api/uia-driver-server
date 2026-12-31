using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

using Uia.DriverServer.Marshals;
using Uia.DriverServer.Marshals.Models;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Extensions;

/// <summary>
/// Sends keyboard and mouse inputs to Windows, one request at a time.
/// </summary>
/// <remarks>
/// The computer has one keyboard and one mouse, whatever the number of sessions. Requests that run through this class
/// never mix their keys, and an input Windows did not accept is reported instead of counted as sent. A failed chord or
/// text releases its keys. <see cref="Send"/> alone leaves them held, because W3C actions can span several requests.
/// </remarks>
/// <param name="sendInput">Sends inputs to Windows and returns how many it accepted, with the last error code.</param>
/// <param name="switchLayout">Activates a keyboard layout and reports the outcome.</param>
/// <param name="pause">Waits for a number of milliseconds.</param>
public sealed class InputDispatcher(
    Func<Input[], (uint NumberOfEvents, int ErrorCode)> sendInput,
    Func<string, (bool IsConfirmed, bool IsMismatch)> switchLayout,
    Action<int> pause
)
{
    #region *** Constants    ***
    /// <summary>
    /// The time, in milliseconds, a key stays down before its release.
    /// </summary>
    /// <remarks>
    /// An application that polls the keyboard misses a shorter key press. The same time separates two attempts to send
    /// a refused input.
    /// </remarks>
    public const int HoldTimeMilliseconds = 10;

    // Serializes the requests of all sessions that use this class, because they share one keyboard and one mouse.
    // The native clicks of the elements and User32 endpoints do not pass here.
    private static readonly Lock Gate = new();

    // Pairs each mouse button press with its release, so a held button can be released later.
    private static readonly Dictionary<MouseEvent, MouseEvent> MouseReleases = new()
    {
        [MouseEvent.LeftDown] = MouseEvent.LeftUp,
        [MouseEvent.MiddleDown] = MouseEvent.MiddleUp,
        [MouseEvent.RightDown] = MouseEvent.RightUp
    };

    // The number of attempts for a refused input; with the hold time between them they last about five seconds.
    private const int MaxAttempts = 500;
    #endregion

    #region *** Properties   ***
    /// <summary>
    /// Gets the dispatcher that controls the real keyboard and mouse.
    /// </summary>
    public static InputDispatcher Default { get; } = new(
        sendInput: inputs => (User32.SendInput(inputs), Marshal.GetLastWin32Error()),
        switchLayout: User32.SwitchKeyboardLayout,
        pause: Thread.Sleep
    );
    #endregion

    #region *** Methods      ***
    /// <summary>
    /// Runs a complete input request while no other request can use the keyboard or the mouse.
    /// </summary>
    /// <param name="request">The request to run, including its pauses and its cleanup.</param>
    /// <remarks>The calling thread can enter again, so a request can call other methods that also ask for it.</remarks>
    public static void InvokeExclusive(Action request)
    {
        lock (Gate)
        {
            request();
        }
    }

    /// <summary>
    /// Releases every held key and button, the last pressed first.
    /// </summary>
    /// <param name="heldInputs">The releases of the held keys and buttons; each is removed once Windows accepts it.</param>
    /// <exception cref="NativeInputException">Windows refused a release, so a key or a button can still be down.</exception>
    public void ResetHeldInputs(List<Input> heldInputs)
    {
        // Send nothing when no key is held, so a clean request never reports a cleanup failure.
        if (heldInputs.Count > 0)
        {
            Send(inputs: [.. Enumerable.Reverse(heldInputs)], heldInputs);
        }
    }

    /// <summary>
    /// Sends inputs in one native call and records which keys and buttons they leave pressed.
    /// </summary>
    /// <param name="inputs">The inputs to send, in order.</param>
    /// <param name="heldInputs">The releases of the keys and buttons that are down; the method keeps it current.</param>
    /// <exception cref="NativeInputException">Windows did not accept every input.</exception>
    public void Send(Input[] inputs, List<Input> heldInputs)
    {
        var sent = 0;
        var errorCode = 0;

        // Windows normally accepts all inputs in the first call. Send only the rest again, so no key is pressed twice.
        for (var attempt = 0; attempt < MaxAttempts && sent < inputs.Length; attempt++)
        {
            // Give Windows a moment before another try.
            if (attempt > 0)
            {
                pause(HoldTimeMilliseconds);
            }

            var remaining = inputs[sent..];
            (var numberOfEvents, errorCode) = sendInput(remaining);

            // Record only what Windows accepted, so a cleanup never releases a key that was not pressed.
            foreach (var input in remaining.Take((int)numberOfEvents))
            {
                UpdateHeldInputs(heldInputs, input);
            }

            sent += (int)numberOfEvents;
        }

        // Stop here when Windows took everything; anything else is a failure the caller must see.
        if (sent == inputs.Length)
        {
            return;
        }

        var message = $"Windows accepted {sent} of {inputs.Length} input events (error code {errorCode}). " +
            "The desktop can be locked, or another program can block input.";
        throw new NativeInputException(message);
    }

    /// <summary>
    /// Presses all keys and holds them, then releases them in reverse order, as in a shortcut.
    /// </summary>
    /// <param name="keys">The keys in the order to press them.</param>
    /// <param name="delay">The pause after each key press, in milliseconds; <c>0</c> presses all keys together.</param>
    /// <exception cref="NativeInputException">Windows did not accept every input; the pressed keys are released.</exception>
    public void SendChord(IReadOnlyList<KeyStroke> keys, int delay)
    {
        // Without a pause the presses are one phase, so they go to Windows in a single call.
        Input[][] presses = delay == 0
            ? [[.. keys.SelectMany(i => i.Down)]]
            : [.. keys.Select(i => i.Down)];

        // Give the application time to see the keys, also when the request asks for no pause.
        var pressTime = delay == 0
            ? HoldTimeMilliseconds
            : delay;

        // Hold every key until the last press, then release them all.
        InvokeWithRelease(
            instance: this,
            request: heldInputs =>
            {
                // Keep earlier keys down while the next one is pressed.
                foreach (var press in presses)
                {
                    Send(inputs: press, heldInputs);
                    pause(pressTime);
                }

                ResetHeldInputs(heldInputs);
            }
        );
    }

    /// <summary>
    /// Presses and releases each key before the next one, as in typing.
    /// </summary>
    /// <param name="keys">The keys in the order to type them.</param>
    /// <param name="delay">The pause after each key, in milliseconds; <c>0</c> adds no pause.</param>
    /// <exception cref="NativeInputException">Windows did not accept every input; the pressed keys are released.</exception>
    public void SendKeys(IReadOnlyList<KeyStroke> keys, int delay)
    {
        // Finish each key before the next one, so no two keys overlap.
        InvokeWithRelease(
            instance: this,
            request: heldInputs =>
            {
                // Hold each key long enough for the application to see it.
                foreach (var key in keys)
                {
                    Send(inputs: key.Down, heldInputs);
                    pause(HoldTimeMilliseconds);
                    Send(inputs: key.Up, heldInputs);
                    Wait(delay);
                }
            }
        );
    }

    /// <summary>
    /// Activates a keyboard layout and waits until Windows confirms it.
    /// </summary>
    /// <param name="layout">The keyboard layout, such as <c>en-US</c>.</param>
    /// <returns>
    /// Whether the layout is active, and whether the window in front is known to use another language. Both are
    /// <see langword="false"/> when Windows gives no answer, for example when no window is in front.
    /// </returns>
    /// <exception cref="InvalidInputException">The driver does not support the layout.</exception>
    public (bool IsConfirmed, bool IsMismatch) SwitchLayout(string layout)
    {
        // Reject an unsupported layout before the window in front is asked to change.
        KeyResolver.AssertLayout(layout);

        return switchLayout(layout);
    }

    /// <summary>
    /// Waits as part of a request.
    /// </summary>
    /// <param name="milliseconds">The time to wait; <c>0</c> returns at once.</param>
    public void Wait(int milliseconds)
    {
        // Skip the call for zero, because even an empty sleep gives up the rest of the time slice.
        if (milliseconds > 0)
        {
            pause(milliseconds);
        }
    }

    // Gets the input that releases the key or button of a press; any other input, such as a move, has none.
    private static Input? GetRelease(Input input)
    {
        var release = input;

        // A key is released with the same identity and the key-up flag.
        if (input.type == (int)SendInputEventType.Keyboard)
        {
            release.union.ki.dwFlags = input.union.ki.dwFlags | (uint)KeyEvent.KeyUp;

            return release;
        }

        // A button is released with its own event.
        if (MouseReleases.TryGetValue((MouseEvent)input.union.mi.dwFlags, out var mouseRelease))
        {
            release.union.mi.dwFlags = (uint)mouseRelease;

            return release;
        }

        // A mouse move, a button release and the wheel hold nothing, so they have nothing to release.
        return null;
    }

    // Runs a request that ends with no key held, also when it fails halfway.
    private static void InvokeWithRelease(InputDispatcher instance, Action<List<Input>> request)
    {
        var heldInputs = new List<Input>();

        // Run the request, and release what it still holds only when it fails.
        try
        {
            request(heldInputs);
        }
        catch (Exception e)
        {
            // Keep the first failure as the cause; report a failed cleanup with it, because a stuck key matters more.
            try
            {
                instance.ResetHeldInputs(heldInputs);
            }
            catch (NativeInputException)
            {
                var message = $"{e.Message} The driver could not release every pressed key.";
                throw new NativeInputException(message, innerException: e);
            }

            throw;
        }
    }

    // Tells whether two inputs address the same key or button in the same direction.
    // The mouse position is left out, because a button is often released where the mouse moved to.
    private static bool TestSameInput(Input left, Input right)
    {
        // A key and a button never match.
        if (left.type != right.type)
        {
            return false;
        }

        // Compare only the fields that identify the key or the button, because the time stamps can differ.
        return left.type == (int)SendInputEventType.Keyboard
            ? (left.union.ki.wVk, left.union.ki.wScan, left.union.ki.dwFlags) ==
                (right.union.ki.wVk, right.union.ki.wScan, right.union.ki.dwFlags)
            : left.union.mi.dwFlags == right.union.mi.dwFlags;
    }

    // Applies one accepted input to the list of held keys and buttons.
    private static void UpdateHeldInputs(List<Input> heldInputs, Input input)
    {
        // A release ends the hold of its key or button.
        var index = heldInputs.FindLastIndex(i => TestSameInput(left: i, right: input));
        if (index >= 0)
        {
            heldInputs.RemoveAt(index);

            return;
        }

        // A press starts a hold, unless the key is already held and this is a repeat.
        var release = GetRelease(input);
        var isPress = release != null && !TestSameInput(left: release.Value, right: input);
        if (isPress && !heldInputs.Exists(i => TestSameInput(left: i, right: release.Value)))
        {
            heldInputs.Add(release.Value);
        }
    }
    #endregion
}
