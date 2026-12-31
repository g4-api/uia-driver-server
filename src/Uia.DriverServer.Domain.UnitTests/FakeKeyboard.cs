using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Collections.Generic;
using System.Linq;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Marshals.Models;

namespace Uia.DriverServer.Domain.UnitTests;

/// <summary>
/// Records the inputs a test sends, so no test presses a key or a button of the computer.
/// </summary>
public sealed class FakeKeyboard
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FakeKeyboard"/> class that accepts every input.
    /// </summary>
    public FakeKeyboard()
    {
        Dispatcher = new InputDispatcher(
            sendInput: Send,
            switchLayout: layout =>
            {
                Layouts.Add(layout);

                return LayoutResult;
            },
            pause: Pauses.Add
        );
    }

    /// <summary>
    /// Gets the accepted inputs of each native call.
    /// </summary>
    public List<Input[]> Calls { get; } = [];

    /// <summary>
    /// Gets the dispatcher that sends to this keyboard.
    /// </summary>
    public InputDispatcher Dispatcher { get; }

    /// <summary>
    /// Gets the layouts the driver asked for.
    /// </summary>
    public List<string> Layouts { get; } = [];

    /// <summary>
    /// Gets or sets the answer to a layout request.
    /// </summary>
    public (bool IsConfirmed, bool IsMismatch) LayoutResult { get; set; } = (IsConfirmed: true, IsMismatch: false);

    /// <summary>
    /// Gets the pauses in milliseconds.
    /// </summary>
    public List<int> Pauses { get; } = [];

    /// <summary>
    /// Gets or sets the scan code whose press is refused; <c>0</c> refuses none.
    /// </summary>
    public ushort RefusedScanCode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether every release is refused.
    /// </summary>
    public bool RefuseReleases { get; set; }

    /// <summary>
    /// Gets all accepted keyboard inputs as readable text, such as <c>1D down</c> or <c>E0 48 up</c>.
    /// </summary>
    public string[] Keys => [.. Calls.SelectMany(i => i).Select(ConvertToText)];

    /// <summary>
    /// Verifies the accepted inputs and their order.
    /// </summary>
    /// <param name="expected">The expected inputs as readable text, such as <c>1D down</c>.</param>
    public void AssertKeys(params string[] expected)
    {
        Assert.AreSequenceEqual(expected, actual: Keys);
    }

    /// <summary>
    /// Verifies the pauses and their order.
    /// </summary>
    /// <param name="expected">The expected pauses in milliseconds.</param>
    public void AssertPauses(params int[] expected)
    {
        Assert.AreSequenceEqual(expected, actual: Pauses);
    }

    /// <summary>
    /// Converts a keyboard input into readable text.
    /// </summary>
    /// <param name="input">The keyboard input.</param>
    /// <returns>
    /// The scan code, the character after <c>U+</c>, or the virtual key after <c>VK</c>, and the direction.
    /// </returns>
    public static string ConvertToText(Input input)
    {
        // Read the direction and the kind of the key from the flags, because one input carries both.
        var keyboardInput = input.union.ki;
        var flags = (KeyEvent)keyboardInput.dwFlags;
        var prefix = flags.HasFlag(KeyEvent.ExtendedKey)
            ? "E0 "
            : string.Empty;
        var direction = flags.HasFlag(KeyEvent.KeyUp)
            ? "up"
            : "down";

        // A character input carries its code in the place of the scan code.
        if (flags.HasFlag(KeyEvent.Unicode))
        {
            return $"U+{keyboardInput.wScan:X4} {direction}";
        }

        return flags.HasFlag(KeyEvent.Scancode)
            ? $"{prefix}{keyboardInput.wScan:X2} {direction}"
            : $"VK {keyboardInput.wVk:X2} {direction}";
    }

    // Accepts the inputs up to the first refused one, as Windows does.
    private (uint NumberOfEvents, int ErrorCode) Send(Input[] inputs)
    {
        var accepted = inputs.TakeWhile(i => !TestRefused(i)).ToArray();

        // Record a call only when Windows took something from it.
        if (accepted.Length > 0)
        {
            Calls.Add(accepted);
        }

        // Report "access denied" for a refused input.
        var errorCode = accepted.Length == inputs.Length
            ? 0
            : 5;

        return ((uint)accepted.Length, errorCode);
    }

    // Tells whether the test asked to refuse this input.
    private bool TestRefused(Input input)
    {
        var isRelease = ((KeyEvent)input.union.ki.dwFlags).HasFlag(KeyEvent.KeyUp);

        return isRelease
            ? RefuseReleases
            : RefusedScanCode != 0 && input.union.ki.wScan == RefusedScanCode;
    }
}
