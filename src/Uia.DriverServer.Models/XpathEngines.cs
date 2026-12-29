using System;

namespace Uia.DriverServer.Models;

/// <summary>
/// Names the XPath engines that can resolve the locators of a session.
/// </summary>
public static class XpathEngines
{
    #region *** Constants    ***

    /// <summary>
    /// The original engine. It converts each locator step to one UI Automation condition.
    /// </summary>
    /// <remarks>
    /// Deprecated. It stays the default for one release so existing flows can be tested on the new engine.
    /// </remarks>
    public const string Legacy = nameof(Legacy);

    /// <summary>
    /// The G4.Uia.Xpath engine. It evaluates the complete locator as XPath 3.1.
    /// </summary>
    public const string Xpath3 = nameof(Xpath3);

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Finds the engine constant that matches a name written in any letter case.
    /// </summary>
    /// <param name="name">The engine name from a capability, a setting or the command line.</param>
    /// <returns>The matching constant, or <c>null</c> when no engine has that name.</returns>
    public static string FindEngine(string name)
    {
        // Compare without case so "xpath3" from a command line selects the same engine as "Xpath3".
        if (Legacy.Equals(value: name, comparisonType: StringComparison.OrdinalIgnoreCase))
        {
            return Legacy;
        }

        // Report an unknown name as null so each caller can choose between a default and an error.
        return Xpath3.Equals(value: name, comparisonType: StringComparison.OrdinalIgnoreCase)
            ? Xpath3
            : null;
    }

    #endregion
}
