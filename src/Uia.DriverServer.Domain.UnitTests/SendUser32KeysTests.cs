using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Collections.Generic;
using System.Linq;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain.UnitTests;

[TestClass]
[TestCategory("SendUser32Keys")]
[TestCategory("UnitTest")]
public sealed class SendUser32KeysTests
{
    [TestMethod(DisplayName = "Verify that a request without options uses the default layout and delay.")]
    public void SendUser32KeysNoOptionsTest()
    {
        // Arrange: a request with keys only, as older clients send it.
        var keyboard = new FakeKeyboard();
        var request = new ScanCodesInputModel
        {
            ScanCodes = ["a"]
        };

        // Act: send the request.
        var statusCode = NewRepository(keyboard).SendUser32Keys(automation: null, request);

        // Assert: the key is typed in US English, and the default pause follows it.
        Assert.AreEqual(expected: 204, actual: statusCode);
        Assert.AreEqual(expected: "en-US", actual: keyboard.Layouts.Single());
        keyboard.AssertKeys("1E down", "1E up");
        keyboard.AssertPauses(
            InputDispatcher.HoldTimeMilliseconds,
            User32KeyboardInputOptions.DefaultDelay
        );
    }

    #region *** Data Set ***
    [DataRow(-1, "en-US", "a")]
    [DataRow(User32KeyboardInputOptions.MaxDelay + 1, "en-US", "a")]
    [DataRow(0, "fr-FR", "a")]
    [DataRow(0, "en-US", "ArrowUp")]
    #endregion
    [TestMethod(DisplayName = "Verify that an unsupported delay, layout or key is rejected before any key is pressed.")]
    public void SendUser32KeysRejectedTest(int delay, string layout, string key)
    {
        // Arrange: a request whose first key is valid, so a late check shows up as a pressed key.
        var keyboard = new FakeKeyboard();
        var request = NewRequest(isSticky: true, delay, layout, "Ctrl", key);

        // Act: send the request.
        Assert.ThrowsExactly<InvalidInputException>(
            () => NewRepository(keyboard).SendUser32Keys(automation: null, request)
        );

        // Assert: neither the layout nor a key changed.
        Assert.IsEmpty(keyboard.Layouts);
        Assert.IsEmpty(keyboard.Calls);
    }

    [TestMethod(DisplayName = "Verify that no key is sent to a window that keeps another language.")]
    public void SendUser32KeysLayoutMismatchTest()
    {
        // Arrange: a window that ignores the layout request.
        var keyboard = new FakeKeyboard
        {
            LayoutResult = (IsConfirmed: false, IsMismatch: true)
        };
        var request = NewRequest(isSticky: false, delay: 0, layout: "he-IL", "ש");

        // Act: send a request.
        Assert.ThrowsExactly<NativeInputException>(
            () => NewRepository(keyboard).SendUser32Keys(automation: null, request)
        );

        // Assert: no wrong letter is typed.
        Assert.IsEmpty(keyboard.Calls);
    }

    [TestMethod(DisplayName = "Verify that keys are sent when Windows cannot tell the layout of the window.")]
    public void SendUser32KeysLayoutUnknownTest()
    {
        // Arrange: a console window, whose layout Windows does not report.
        var keyboard = new FakeKeyboard
        {
            LayoutResult = (IsConfirmed: false, IsMismatch: false)
        };

        // Act: send a request.
        NewRepository(keyboard).SendUser32Keys(
            automation: null,
            NewRequest(isSticky: false, delay: 0, layout: "en-US", "Enter")
        );

        // Assert: the key is sent.
        keyboard.AssertKeys("1C down", "1C up");
    }

    [TestMethod(DisplayName = "Verify that a letter needs Shift as typed text and not as part of a shortcut.")]
    public void SendUser32KeysUppercaseTest()
    {
        // Arrange: one keyboard for the shortcut and one for the text.
        var shortcut = new FakeKeyboard();
        var text = new FakeKeyboard();

        // Act: send the same uppercase letter both ways.
        NewRepository(shortcut).SendUser32Keys(
            automation: null,
            NewRequest(isSticky: true, delay: 0, layout: "en-US", "C")
        );
        NewRepository(text).SendUser32Keys(
            automation: null,
            textData: new TextInputModel { Text = "C" }
        );

        // Assert: only the text presses Shift.
        shortcut.AssertKeys("2E down", "2E up");
        text.AssertKeys("2A down", "2E down", "2E up", "2A up");
    }

    // Creates a repository that sends to the fake keyboard.
    private static SessionsRepository NewRepository(FakeKeyboard keyboard)
    {
        return new SessionsRepository(
            sessions: new Dictionary<string, UiaSessionResponseModel>(),
            NullLogger<SessionsRepository>.Instance,
            keyboard.Dispatcher
        );
    }

    // Creates a complete keyboard request.
    private static ScanCodesInputModel NewRequest(
        bool isSticky,
        int delay,
        string layout,
        params string[] keys
    ) => new()
    {
        ScanCodes = keys,
        Options = new User32KeyboardInputOptions
        {
            Delay = delay,
            KeyboardLayout = layout,
            StickyKeys = isSticky
        }
    };
}
