using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Linq;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Marshals.Models;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain.UnitTests;

[TestClass]
[TestCategory("KeyResolver")]
[TestCategory("UnitTest")]
public sealed class KeyResolverTests
{
    [TestMethod(DisplayName = "Verify that every W3C key token except Null names a key the driver can press in " +
        "every layout.")]
    public void NewKeyStrokeAllTokensTest()
    {
        // Act: resolve every token in every layout; an unknown name throws and fails the test.
        foreach (var layout in CodeMaps.GetLayouts())
        {
            foreach (var token in CodeMaps.WebDriverKeys.Keys)
            {
                var stroke = KeyResolver.NewKeyStroke(key: token, layout);

                // Assert: one press and one release exist for the token.
                Assert.HasCount(expected: 1, collection: stroke.Down);
                Assert.HasCount(expected: 1, collection: stroke.Up);
            }
        }
    }

    #region *** Data Set ***
    [DataRow("Up", "E0 48")]
    [DataRow("Down", "E0 50")]
    [DataRow("Left", "E0 4B")]
    [DataRow("Right", "E0 4D")]
    [DataRow("Home", "E0 47")]
    [DataRow("End", "E0 4F")]
    [DataRow("PgUp", "E0 49")]
    [DataRow("PgDn", "E0 51")]
    [DataRow("Ins", "E0 52")]
    [DataRow("Del", "E0 53")]
    [DataRow("PrtSc", "E0 37")]
    [DataRow("Win", "E0 5B")]
    [DataRow("LWin", "E0 5B")]
    [DataRow("RWin", "E0 5C")]
    [DataRow("win", "E0 5B")]
    [DataRow("RCtrl", "E0 1D")]
    [DataRow("RAlt", "E0 38")]
    [DataRow("Num Enter", "E0 1C")]
    [DataRow("Num /", "E0 35")]
    [DataRow("Ctrl", "1D")]
    [DataRow("LCtrl", "1D")]
    [DataRow("Alt", "38")]
    [DataRow("LAlt", "38")]
    [DataRow("Shift", "2A")]
    [DataRow("LShift", "2A")]
    [DataRow("RShift", "36")]
    [DataRow("Enter", "1C")]
    [DataRow("Tab", "0F")]
    [DataRow("F5", "3F")]
    [DataRow("F11", "57")]
    [DataRow("F12", "58")]
    [DataRow("Num", "45")]
    [DataRow("Num 0", "52")]
    [DataRow("Num 5", "4C")]
    [DataRow("Num Del", "53")]
    [DataRow("c", "2E")]
    [DataRow("C", "2E")]
    [DataRow("Pause", "VK 13")]
    [DataRow("\uE00B", "VK 13")]
    [DataRow("\uE013", "E0 48")]
    [DataRow("\uE01A", "52")]
    [DataRow("\uE01B", "4F")]
    [DataRow("\uE01C", "50")]
    [DataRow("\uE01D", "51")]
    [DataRow("\uE01E", "4B")]
    [DataRow("\uE01F", "4C")]
    [DataRow("\uE020", "4D")]
    [DataRow("\uE021", "47")]
    [DataRow("\uE022", "48")]
    [DataRow("\uE023", "49")]
    [DataRow("\uE028", "53")]
    [DataRow("\uE03D", "E0 5B")]
    [DataRow("\uE054", "E0 49")]
    [DataRow("\uE055", "E0 51")]
    [DataRow("\uE056", "E0 4F")]
    [DataRow("\uE057", "E0 47")]
    [DataRow("\uE058", "E0 4B")]
    [DataRow("\uE059", "E0 48")]
    [DataRow("\uE05A", "E0 4D")]
    [DataRow("\uE05B", "E0 50")]
    [DataRow("\uE05C", "E0 52")]
    [DataRow("\uE05D", "E0 53")]
    [DataRow("\\uE013", "E0 48")]
    [DataRow("\\uE01A", "52")]
    #endregion
    [TestMethod(DisplayName = "Verify that a key name or a W3C token presses and releases its own native key.")]
    public void NewKeyStrokeTest(string key, string expected)
    {
        // Act: resolve the key for the US English layout.
        var stroke = KeyResolver.NewKeyStroke(key, layout: "en-US");

        // Assert: the press and the release carry the same identity, including the extended prefix.
        Assert.AreEqual(expected: $"{expected} down", actual: ConvertToText(stroke.Down));
        Assert.AreEqual(expected: $"{expected} up", actual: ConvertToText(stroke.Up));
    }

    [TestMethod(DisplayName = "Verify that a layout decides which key types a character.")]
    public void NewKeyStrokeLayoutTest()
    {
        // Act: resolve the Hebrew letter Shin, which is on the A key.
        var stroke = KeyResolver.NewKeyStroke(key: "ש", layout: "he-IL");

        // Assert: the letter resolves in its own layout and is rejected in the other one.
        Assert.AreEqual(expected: "1E down", actual: ConvertToText(stroke.Down));
        Assert.ThrowsExactly<InvalidInputException>(() => KeyResolver.NewKeyStroke(
            key: "ש",
            layout: "en-US"
        ));
    }

    #region *** Data Set ***
    [DataRow("ArrowUp")]
    [DataRow("")]
    [DataRow(null)]
    [DataRow("\uE000")]
    [DataRow("\\uE000")]
    [DataRow("\n")]
    #endregion
    [TestMethod(DisplayName = "Verify that an unknown key is rejected and never becomes a made-up scan code.")]
    public void NewKeyStrokeUnknownKeyTest(string key)
    {
        // Act: resolve the unknown key as a shortcut key and as typed text.
        var error = Assert.ThrowsExactly<InvalidInputException>(() => KeyResolver.NewKeyStroke(
            key,
            layout: "en-US"
        ));
        Assert.ThrowsExactly<InvalidInputException>(() => KeyResolver.NewCharacterStroke(
            key,
            layout: "en-US"
        ));

        // Assert: the message names the layout, so the caller can tell why the key is unknown.
        Assert.Contains(substring: "en-US", value: error.Message);
    }

    #region *** Data Set ***
    [DataRow("fr-FR")]
    [DataRow("")]
    [DataRow(null)]
    #endregion
    [TestMethod(DisplayName = "Verify that an unsupported layout is rejected and the message lists the supported " +
        "ones.")]
    public void NewKeyStrokeUnknownLayoutTest(string layout)
    {
        // Act: resolve a known key and a shifted character in a layout the driver does not have.
        var error = Assert.ThrowsExactly<InvalidInputException>(() => KeyResolver.NewKeyStroke(
            key: "a",
            layout
        ));
        Assert.ThrowsExactly<InvalidInputException>(() => KeyResolver.NewCharacterStroke(
            key: "A",
            layout
        ));

        // Assert: the caller learns which layouts exist.
        Assert.Contains(substring: "en-US, he-IL", value: error.Message);
    }

    [TestMethod(DisplayName = "Verify that a character that needs Shift holds Shift during the key press.")]
    public void NewCharacterStrokeModifiedTest()
    {
        // Act: resolve an exclamation mark, which is Shift and 1.
        var stroke = KeyResolver.NewCharacterStroke(key: "!", layout: "en-US");

        // Assert: Shift is pressed first and released last.
        Assert.AreEqual(expected: "2A down, 02 down", actual: ConvertToText(stroke.Down));
        Assert.AreEqual(expected: "02 up, 2A up", actual: ConvertToText(stroke.Up));
    }

    #region *** Data Set ***
    [DataRow("en-US")]
    [DataRow("he-IL")]
    #endregion
    [TestMethod(DisplayName = "Verify that the euro sign is sent as a character and presses no other key.")]
    public void NewCharacterStrokeEuroTest(string layout)
    {
        // Act: resolve the euro sign, which has no key in the US English layout.
        var stroke = KeyResolver.NewCharacterStroke(key: "€", layout);

        // Assert: one character input, and no modifier.
        Assert.AreEqual(expected: "U+20AC down", actual: ConvertToText(stroke.Down));
        Assert.AreEqual(expected: "U+20AC up", actual: ConvertToText(stroke.Up));
    }

    // Converts the inputs of a key stroke into readable text.
    private static string ConvertToText(Input[] inputs)
    {
        return string.Join(", ", inputs.Select(FakeKeyboard.ConvertToText));
    }
}
