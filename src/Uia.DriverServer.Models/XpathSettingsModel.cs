namespace Uia.DriverServer.Models;

/// <summary>
/// Holds the server-wide XPath settings that apply to every session without its own choice.
/// </summary>
public class XpathSettingsModel
{
    #region *** Properties   ***

    /// <summary>
    /// Gets or sets the engine used by sessions that send no <c>xpathEngine</c> option.
    /// </summary>
    /// <value>One of the <see cref="XpathEngines"/> names. The default is <see cref="XpathEngines.Legacy"/>.</value>
    public string Engine { get; set; } = XpathEngines.Legacy;

    #endregion
}
