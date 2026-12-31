using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Collections.Generic;

using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain.UnitTests;

[TestClass]
[TestCategory("ActionsRepository")]
[TestCategory("UnitTest")]
public sealed class ActionsRepositoryTests
{
    [TestMethod(DisplayName = "Verify that the release request frees held keys in reverse order and only once.")]
    public void ReleaseActionsTest()
    {
        // Arrange: a session that pressed three keys and released one of them.
        var keyboard = new FakeKeyboard();
        var session = new UiaSessionResponseModel();
        var repository = new ActionsRepository(keyboard.Dispatcher);
        var source = NewSource(
            NewKey("keyDown", "\uE009"),
            NewKey("keyDown", "\uE008"),
            NewKey("keyDown", "a"),
            NewKey("keyUp", "a")
        );
        repository.SendActions(session, NewActions(source));
        keyboard.Calls.Clear();

        // Act: release twice.
        repository.ResetActions(session);
        repository.ResetActions(session);

        // Assert: Shift is released before Ctrl, and the second request finds nothing to release.
        keyboard.AssertKeys("2A up", "1D up");
    }

    [TestMethod(DisplayName = "Verify that a W3C key uses the keyboard layout of its session.")]
    public void SendActionsLayoutTest()
    {
        // Arrange: a session whose client set the Hebrew layout.
        var keyboard = new FakeKeyboard();
        var session = new UiaSessionResponseModel
        {
            KeyboardLayout = "he-IL"
        };

        // Act: press the letter Shin and the Up arrow.
        new ActionsRepository(keyboard.Dispatcher).SendActions(
            session,
            NewActions(NewSource(NewKey("keyDown", "ש"), NewKey("keyDown", "\uE013")))
        );

        // Assert: the letter presses its Hebrew key, and the arrow carries the extended prefix.
        keyboard.AssertKeys("1E down", "E0 48 down");
    }

    [TestMethod(DisplayName = "Verify that an actions request without actions is rejected.")]
    public void SendActionsMissingActionsTest()
    {
        // Arrange: a request without its only field.
        var repository = new ActionsRepository(new FakeKeyboard().Dispatcher);
        var session = new UiaSessionResponseModel();

        // Act: send the request.
        var error = Assert.ThrowsExactly<InvalidInputException>(
            () => repository.SendActions(session, actionsModel: new ActionsModel())
        );

        // Assert: the message names what is missing.
        Assert.Contains(substring: "'actions'", value: error.Message);
    }

    [TestMethod(DisplayName = "Verify that an empty input source is rejected.")]
    public void SendActionsNullSourceTest()
    {
        // Arrange: a request whose only source is null.
        var repository = new ActionsRepository(new FakeKeyboard().Dispatcher);
        var actions = NewActions([null]);

        // Act and assert: the client gets a rejection instead of a server error.
        Assert.ThrowsExactly<InvalidInputException>(() => repository.SendActions(
            session: new UiaSessionResponseModel(),
            actions
        ));
    }

    [TestMethod(DisplayName = "Verify that an unsupported action is rejected before any action runs.")]
    public void SendActionsRejectedTest()
    {
        // Arrange: requests with a valid first key and one problem after it.
        Dictionary<string, object>[] problems =
        [
            new() { ["type"] = "scroll" },
            new() { ["value"] = "a" },
            new() { ["type"] = "keyDown" },
            new() { ["type"] = "pointerDown" },
            new()
            {
                ["type"] = "pause",
                ["duration"] = -1
            },
            NewKey("keyDown", "ArrowUp"),
            new()
            {
                ["type"] = "pointerMove",
                ["x"] = "abc"
            },
            new()
            {
                ["type"] = "pointerMove",
                ["y"] = 1.5
            },
            new()
            {
                ["type"] = "pointerMove",
                ["origin"] = "window"
            },
            new()
            {
                ["type"] = "pointerMove",
                ["origin"] = "{}"
            },
            new()
            {
                ["type"] = "pointerMove",
                ["origin"] = """{"element-6066-11e4-a52e-4f735466cecf":"unknown"}"""
            },
            null
        ];

        // Check each problem on a keyboard of its own.
        foreach (var problem in problems)
        {
            var keyboard = new FakeKeyboard();
            var repository = new ActionsRepository(keyboard.Dispatcher);
            var session = new UiaSessionResponseModel();
            var actions = NewActions(NewSource(NewKey("keyDown", "a"), problem));

            // Act: send the request.
            Assert.ThrowsExactly<InvalidInputException>(() => repository.SendActions(
                session,
                actions
            ));

            // Assert: the valid first key is not pressed either.
            Assert.IsEmpty(keyboard.Calls);
        }
    }

    [TestMethod(DisplayName = "Verify that all sources run their actions of one tick before the next tick starts.")]
    public void SendActionsTicksTest()
    {
        // Arrange: two sources of different length; the second one adds a pause to the first tick.
        var keyboard = new FakeKeyboard();
        var actions = NewActions(
            NewSource(
                NewKey("keyDown", "a"),
                NewKey("keyDown", "b"),
                NewKey("keyUp", "b")
            ),
            NewSource(NewPause(300), NewKey("keyDown", "c"))
        );

        // Act: run the sources.
        new ActionsRepository(keyboard.Dispatcher).SendActions(
            new UiaSessionResponseModel(),
            actions
        );

        // Assert: "c" of the second source comes between "b" and its release, and the pause delays both sources once.
        keyboard.AssertKeys("1E down", "30 down", "2E down", "30 up");
        Assert.AreEqual(expected: 300, actual: keyboard.Pauses[1]);
        Assert.ContainsSingle(predicate: i => i == 300, collection: keyboard.Pauses);
    }

    // Creates an actions request from its input sources.
    private static ActionsModel NewActions(params ActionsModel.ActionModel[] sources) => new()
    {
        Actions = sources
    };

    // Creates a key action.
    private static Dictionary<string, object> NewKey(string type, string value) => new()
    {
        ["type"] = type,
        ["value"] = value
    };

    // Creates a pause action.
    private static Dictionary<string, object> NewPause(int duration) => new()
    {
        ["type"] = "pause",
        ["duration"] = duration
    };

    // Creates an input source from its actions.
    private static ActionsModel.ActionModel NewSource(params Dictionary<string, object>[] actions) => new()
    {
        Actions = actions
    };
}
