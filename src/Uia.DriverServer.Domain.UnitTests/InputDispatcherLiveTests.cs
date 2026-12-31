using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Marshals;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain.UnitTests;

[TestClass]
[TestCategory("InputDispatcher")]
[TestCategory("LocalOnly")]
public sealed class InputDispatcherLiveTests
{
    // The virtual key of the left Shift key. The tests press only Shift keys, which change nothing on their own.
    private const int LeftShift = 0xA0;

    // The virtual key of the right Shift key.
    private const int RightShift = 0xA1;

    [TestMethod(DisplayName = "Verify on real Windows that a shortcut holds its keys together and releases them.")]
    public void SendChordTest()
    {
        // Arrange: a dispatcher that sends real input and reads the keyboard during each pause.
        var isHeldTogether = false;
        var dispatcher = new InputDispatcher(
            sendInput: inputs => (User32.SendInput(inputs), Marshal.GetLastWin32Error()),
            switchLayout: _ => default,
            pause: milliseconds =>
            {
                Thread.Sleep(milliseconds);
                isHeldTogether |= TestDown(LeftShift) && TestDown(RightShift);
            }
        );

        // Act: press both Shift keys as one shortcut.
        InputDispatcher.InvokeExclusive(() => dispatcher.SendChord(NewKeys(), delay: 50));

        // Assert: Windows saw both keys down at the same time and none afterwards.
        Assert.IsTrue(isHeldTogether);
        AssertReleased();
    }

    [TestMethod(DisplayName = "Verify on real Windows that a shortcut that fails halfway leaves no key pressed.")]
    public void SendChordFailureTest()
    {
        // Arrange: a dispatcher that sends the first press and every release, and refuses the second press.
        var isPressed = false;
        var calls = 0;
        var dispatcher = new InputDispatcher(
            sendInput: inputs =>
            {
                calls++;
                var text = FakeKeyboard.ConvertToText(inputs[0]);
                var isRefused = calls > 1 && text.EndsWith("down", StringComparison.Ordinal);

                return isRefused
                    ? (0u, 5)
                    : (User32.SendInput(inputs), Marshal.GetLastWin32Error());
            },
            switchLayout: _ => default,
            pause: _ =>
            {
                Thread.Sleep(1);
                isPressed |= TestDown(LeftShift);
            }
        );

        // Act: send the shortcut, which fails on its second key.
        Assert.ThrowsExactly<NativeInputException>(
            () => InputDispatcher.InvokeExclusive(() => dispatcher.SendChord(NewKeys(), delay: 50))
        );

        // Assert: the first key was really down and is released.
        Assert.IsTrue(isPressed);
        AssertReleased();
    }

    [TestMethod(DisplayName = "Verify on real Windows that the release request frees a key that W3C actions hold.")]
    public void ReleaseActionsTest()
    {
        // Arrange: a session and a request that presses Shift and never releases it.
        var session = new UiaSessionResponseModel();
        var repository = new ActionsRepository();
        var actions = new ActionsModel
        {
            Actions =
            [
                new ActionsModel.ActionModel
                {
                    Actions =
                    [
                        new Dictionary<string, object>
                        {
                            ["type"] = "keyDown",
                            ["value"] = "\uE008"
                        }
                    ]
                }
            ]
        };

        try
        {
            // Act: press the key; it stays down after the request, as the W3C specification defines.
            repository.SendActions(session, actions);

            // Assert: Windows sees the key as pressed after the request ended.
            Assert.IsTrue(TestDown(LeftShift));
        }
        finally
        {
            // Release it through the driver, which also cleans up after a failed assertion.
            repository.ResetActions(session);
        }

        // Assert: Windows sees the key as released.
        AssertReleased();
    }

    // Verifies that Windows sees both Shift keys as released.
    private static void AssertReleased()
    {
        // Give Windows a moment to apply the last input.
        Thread.Sleep(20);

        Assert.IsFalse(TestDown(LeftShift));
        Assert.IsFalse(TestDown(RightShift));
    }

    // Reads the current state of a key from Windows. DllImport stays, as in User32, because the source generator of
    // LibraryImport needs unsafe blocks, which this project does not allow.
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    // Tells whether Windows sees a key as down; the highest bit carries the current state.
    private static bool TestDown(int virtualKey)
    {
        return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    // Resolves the two Shift keys.
    private static KeyStroke[] NewKeys() =>
    [
        KeyResolver.NewKeyStroke(key: "LShift", layout: "en-US"),
        KeyResolver.NewKeyStroke(key: "RShift", layout: "en-US")
    ];
}
