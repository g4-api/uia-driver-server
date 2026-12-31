using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Uia.DriverServer.Marshals;
using Uia.DriverServer.Marshals.Models;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Extensions;

/// <summary>
/// Converts key names and characters into native keyboard inputs.
/// </summary>
/// <remarks>
/// This is the only place that turns a key into scan codes, so the User32 endpoints and the W3C actions endpoint press
/// the same key for the same name. It never presses a key and never changes the active keyboard layout. A key it does
/// not know is rejected, because sending a made-up scan code presses a different key.
/// </remarks>
public static class KeyResolver
{
    #region *** Constants    ***
    // The length of a W3C key token written as escaped text, such as \uE013, which some clients send.
    private const int EscapedTokenLength = 6;
    #endregion

    #region *** Methods      ***
    /// <summary>
    /// Verifies that the driver has a key map for a keyboard layout.
    /// </summary>
    /// <param name="layout">The keyboard layout, such as <c>en-US</c>.</param>
    /// <exception cref="InvalidInputException">The driver does not support the layout.</exception>
    public static void AssertLayout(string layout)
    {
        // Compare without letter case, because the key maps and the native layouts are matched the same way.
        var layouts = CodeMaps.GetLayouts();
        if (layouts.Contains(value: layout, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        // Name the supported layouts, so the caller can correct the request without reading the documents.
        var message = $"The keyboard layout '{layout}' is not supported. Use one of: {string.Join(", ", layouts)}.";
        throw new InvalidInputException(message);
    }

    /// <summary>
    /// Converts a typed character or a key name into the inputs that press and release it.
    /// </summary>
    /// <param name="key">The character or the key name, such as <c>a</c>, <c>A</c>, or <c>Enter</c>.</param>
    /// <param name="layout">The keyboard layout, such as <c>en-US</c>.</param>
    /// <returns>The key stroke; a character that needs Shift also presses and releases Shift.</returns>
    /// <exception cref="InvalidInputException">The layout or the key is not supported.</exception>
    public static KeyStroke NewCharacterStroke(string key, string layout)
    {
        // A character without a key goes to Windows as text, which works in every supported layout.
        if (key != null && CodeMaps.UnicodeCharacters.Contains(key))
        {
            // The text does not depend on the layout, but a wrong layout name is still an error of the request.
            AssertLayout(layout);

            return new KeyStroke(
                Down: [NewUnicodeInput(key[0], isPress: true)],
                Up: [NewUnicodeInput(key[0], isPress: false)]
            );
        }

        // A character such as "A" or "!" is typed with Shift; every other key is a plain key stroke.
        if (key == null || !CodeMaps.ModifiedKeys.TryGetValue(key, out var modifiedKey))
        {
            return NewKeyStroke(key, layout);
        }

        // Reject an unknown layout here too, because the modified keys do not read the layout map.
        AssertLayout(layout);

        // Press the modifier first and release it last, so the application sees it held during the whole key press.
        return new KeyStroke(
            Down:
            [
                NewScanCodeInput(modifiedKey.Modifier, isExtended: false, isPress: true),
                NewScanCodeInput(modifiedKey.ModifiedKeyCode, isExtended: false, isPress: true)
            ],
            Up:
            [
                NewScanCodeInput(modifiedKey.ModifiedKeyCode, isExtended: false, isPress: false),
                NewScanCodeInput(modifiedKey.Modifier, isExtended: false, isPress: false)
            ]
        );
    }

    /// <summary>
    /// Converts a key name into the inputs that press and release that one key.
    /// </summary>
    /// <param name="key">The key name, such as <c>Ctrl</c>, <c>Num 5</c>, or a W3C key token.</param>
    /// <param name="layout">The keyboard layout, such as <c>en-US</c>.</param>
    /// <returns>The key stroke. A letter never adds Shift, so <c>C</c> fits a shortcut such as <c>Ctrl+C</c>.</returns>
    /// <exception cref="InvalidInputException">The layout or the key is not supported.</exception>
    public static KeyStroke NewKeyStroke(string key, string layout)
    {
        // Reject an unknown layout first, because it has no key map to search.
        AssertLayout(layout);

        // Read a W3C key token by its key name, so both spellings resolve through the same maps.
        var name = ConvertToKeyName(key);

        // Pause and a few old keys have no single scan code, so Windows identifies them by virtual key.
        if (CodeMaps.VirtualKeys.TryGetValue(name, out var virtualKey))
        {
            return new KeyStroke(
                Down: [NewVirtualKeyInput(virtualKey, isPress: true)],
                Up: [NewVirtualKeyInput(virtualKey, isPress: false)]
            );
        }

        // Stop before any key is pressed when the name is unknown.
        if (!CodeMaps.GetLayoutMap(layout).TryGetValue(name, out var scanCode))
        {
            var message = $"The key '{key}' is not supported in the keyboard layout '{layout}'.";
            throw new InvalidInputException(message);
        }

        // Decide the extended flag by name, because keypad keys share scan codes with the navigation keys.
        var isExtended = CodeMaps.ExtendedKeys.Contains(name);

        return new KeyStroke(
            Down: [NewScanCodeInput(scanCode, isExtended, isPress: true)],
            Up: [NewScanCodeInput(scanCode, isExtended, isPress: false)]
        );
    }

    // Reads a W3C key token, sent as the character itself or as escaped text, as a key name.
    // Any other key is already a name; a missing key becomes an empty name, which no map contains.
    private static string ConvertToKeyName(string key)
    {
        // Name nothing when the key is missing.
        if (string.IsNullOrEmpty(key))
        {
            return string.Empty;
        }

        // Turn escaped text such as \uE013 into the character it stands for.
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        var isEscaped = key.Length == EscapedTokenLength && key.StartsWith(@"\u", comparison);
        ushort code = 0;
        var isToken = isEscaped && ushort.TryParse(
            key.AsSpan(start: 2),
            NumberStyles.HexNumber,
            CultureInfo.InvariantCulture,
            out code
        );
        var token = isToken
            ? $"{(char)code}"
            : key;

        return CodeMaps.WebDriverKeys.GetValueOrDefault(token, defaultValue: key);
    }

    // Creates the native structure all kinds of keyboard input share.
    private static Input NewKeyboardInput(
        ushort virtualKey,
        ushort scanCode,
        KeyEvent keyEvent
    ) => new()
    {
        type = (int)SendInputEventType.Keyboard,
        union = new InputUnion
        {
            ki = new KeyboardInput
            {
                wVk = virtualKey,
                wScan = scanCode,
                dwFlags = (uint)keyEvent,
                dwExtraInfo = User32.GetMessageExtraInformation()
            }
        }
    };

    // Creates one keyboard input that identifies the key by its scan code.
    private static Input NewScanCodeInput(ushort scanCode, bool isExtended, bool isPress)
    {
        // Combine the direction with the extended flag, which tells an arrow key from a keypad digit.
        var direction = isPress
            ? KeyEvent.KeyDown
            : KeyEvent.KeyUp;
        var extension = isExtended
            ? KeyEvent.ExtendedKey
            : KeyEvent.KeyDown;
        var keyEvent = KeyEvent.Scancode | direction | extension;

        return NewKeyboardInput(virtualKey: 0, scanCode, keyEvent);
    }

    // Creates one keyboard input that carries a character instead of a key.
    private static Input NewUnicodeInput(char character, bool isPress)
    {
        // Send the character itself, so no keyboard layout has to contain it.
        var direction = isPress
            ? KeyEvent.KeyDown
            : KeyEvent.KeyUp;
        var keyEvent = KeyEvent.Unicode | direction;

        return NewKeyboardInput(virtualKey: 0, scanCode: character, keyEvent);
    }

    // Creates one keyboard input that identifies the key by its virtual key.
    private static Input NewVirtualKeyInput(ushort virtualKey, bool isPress)
    {
        // Leave the scan code empty, so Windows takes the key from its virtual key.
        var keyEvent = isPress
            ? KeyEvent.KeyDown
            : KeyEvent.KeyUp;

        return NewKeyboardInput(virtualKey, scanCode: 0, keyEvent);
    }
    #endregion
}
