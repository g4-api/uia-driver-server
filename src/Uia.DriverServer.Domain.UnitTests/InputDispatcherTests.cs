using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Marshals.Models;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain.UnitTests;

[TestClass]
[TestCategory("InputDispatcher")]
[TestCategory("UnitTest")]
public sealed class InputDispatcherTests
{
    // Gets or sets the context of the running test, which stops the parallel requests when the run is canceled.
    public TestContext TestContext { get; set; }

    [TestMethod(DisplayName = "Verify that two requests at the same time never mix their inputs.")]
    public async Task InvokeExclusiveConcurrentTestAsync()
    {
        // Arrange: a log that several requests write to, with a pause in the middle that invites mixing.
        var log = new List<int>();
        var requests = Enumerable.Range(start: 0, count: 4).Select(id => Task.Run(
            action: () => InputDispatcher.InvokeExclusive(() =>
            {
                log.Add(id);
                Thread.Sleep(20);
                log.Add(id);
            }),
            cancellationToken: TestContext.CancellationToken
        ));

        // Act: run all requests together.
        await Task.WhenAll(requests);

        // Assert: the two entries of each request stand next to each other.
        Assert.HasCount(expected: 8, collection: log);
        Assert.IsTrue(log.Chunk(2).All(i => i[0] == i[1]), message: string.Join(",", log));
    }

    [TestMethod(DisplayName = "Verify that a shortcut without a delay presses all keys in one native call and " +
        "releases them in reverse order.")]
    public void SendChordNoDelayTest()
    {
        // Arrange: a keyboard that accepts everything.
        var keyboard = new FakeKeyboard();

        // Act: send Ctrl+Shift+Up.
        keyboard.Dispatcher.SendChord(NewKeys("Ctrl", "LShift", "Up"), delay: 0);

        // Assert: one call presses and one call releases, and only the short hold separates them.
        Assert.HasCount(expected: 2, collection: keyboard.Calls);
        keyboard.AssertKeys("1D down", "2A down", "E0 48 down", "E0 48 up", "2A up", "1D up");
        keyboard.AssertPauses(InputDispatcher.HoldTimeMilliseconds);
    }

    [TestMethod(DisplayName = "Verify that a shortcut with a delay pauses after every key press.")]
    public void SendChordDelayTest()
    {
        // Arrange: a keyboard that accepts everything.
        var keyboard = new FakeKeyboard();

        // Act: send Ctrl+C with a pause.
        keyboard.Dispatcher.SendChord(NewKeys("Ctrl", "C"), delay: 50);

        // Assert: each press is its own call, followed by the requested pause.
        Assert.HasCount(expected: 3, collection: keyboard.Calls);
        keyboard.AssertPauses(50, 50);
    }

    #region *** Data Set ***
    [DataRow(0)]
    [DataRow(50)]
    #endregion
    [TestMethod(DisplayName = "Verify that a shortcut that fails halfway releases exactly the keys it pressed.")]
    public void SendChordFailureTest(int delay)
    {
        // Arrange: a keyboard that refuses the third key.
        var keyboard = new FakeKeyboard
        {
            RefusedScanCode = 0x38
        };

        // Act: send four keys, of which two are accepted.
        var error = Assert.ThrowsExactly<NativeInputException>(
            () => keyboard.Dispatcher.SendChord(NewKeys("Ctrl", "LShift", "Alt", "Up"), delay)
        );

        // Assert: the two pressed keys are released, the other two are never touched, and the error code is reported.
        keyboard.AssertKeys("1D down", "2A down", "2A up", "1D up");
        Assert.Contains(substring: "error code 5", value: error.Message);
    }

    [TestMethod(DisplayName = "Verify that a cleanup that fails too is reported with the first failure as its cause.")]
    public void SendChordFailedReleaseTest()
    {
        // Arrange: a keyboard that refuses the second key and every release.
        var keyboard = new FakeKeyboard
        {
            RefusedScanCode = 0x2A,
            RefuseReleases = true
        };

        // Act: send a shortcut that fails halfway.
        var error = Assert.ThrowsExactly<NativeInputException>(
            () => keyboard.Dispatcher.SendChord(NewKeys("Ctrl", "LShift"), delay: 0)
        );

        // Assert: the caller learns that a key can still be down.
        Assert.Contains(substring: "could not release every pressed key", value: error.Message);
        Assert.IsNotNull(error.InnerException);
    }

    [TestMethod(DisplayName = "Verify that typed keys are released one by one and that a delay of 0 adds no pause.")]
    public void SendKeysNoDelayTest()
    {
        // Arrange: a keyboard that accepts everything.
        var keyboard = new FakeKeyboard();

        // Act: type two letters without a delay.
        keyboard.Dispatcher.SendKeys(NewKeys("a", "b"), delay: 0);

        // Assert: each key is released before the next press, and only the short holds take time.
        keyboard.AssertKeys("1E down", "1E up", "30 down", "30 up");
        keyboard.AssertPauses(
            InputDispatcher.HoldTimeMilliseconds,
            InputDispatcher.HoldTimeMilliseconds
        );
    }

    [TestMethod(DisplayName = "Verify that inputs Windows accepts partly are completed without pressing a key twice.")]
    public void SendPartialAcceptanceTest()
    {
        // Arrange: a sender that accepts one input per call.
        var sent = new List<string>();
        var heldInputs = new List<Input>();
        var dispatcher = new InputDispatcher(
            sendInput: inputs =>
            {
                sent.Add(FakeKeyboard.ConvertToText(inputs[0]));

                return (NumberOfEvents: 1, ErrorCode: 0);
            },
            switchLayout: _ => default,
            pause: _ => { }
        );

        // Act: send two presses at once.
        dispatcher.Send([.. NewKeys("Ctrl", "Alt").SelectMany(i => i.Down)], heldInputs);

        // Assert: each key is pressed once and both are known as held.
        Assert.AreEqual(expected: "1D down, 38 down", actual: string.Join(", ", sent));
        Assert.HasCount(expected: 2, collection: heldInputs);
    }

    // Resolves key names in the US English layout.
    private static KeyStroke[] NewKeys(params string[] keys)
    {
        return [.. keys.Select(i => KeyResolver.NewKeyStroke(key: i, layout: "en-US"))];
    }
}
