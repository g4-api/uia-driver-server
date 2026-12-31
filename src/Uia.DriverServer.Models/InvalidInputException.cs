using System;

namespace Uia.DriverServer.Models;

/// <summary>
/// Reports an input request the driver cannot accept, such as an unknown key name or a negative delay.
/// </summary>
/// <remarks>
/// The driver throws it before any key or button is pressed, so a rejected request never changes the input state of
/// the computer. The error handling middleware answers it with 400 and the W3C error <c>invalid argument</c>.
/// </remarks>
public class InvalidInputException : Exception
{
    #region *** Constructors ***
    /// <summary>
    /// Initializes a new instance of the <see cref="InvalidInputException"/> class.
    /// </summary>
    public InvalidInputException()
    { }

    /// <summary>
    /// Initializes a new instance of the <see cref="InvalidInputException"/> class with an explanation.
    /// </summary>
    /// <param name="message">What is wrong with the request and which values are accepted.</param>
    public InvalidInputException(string message)
        : base(message)
    { }

    /// <summary>
    /// Initializes a new instance of the <see cref="InvalidInputException"/> class with the failure that caused it.
    /// </summary>
    /// <param name="message">What is wrong with the request and which values are accepted.</param>
    /// <param name="innerException">The failure that showed the problem.</param>
    public InvalidInputException(string message, Exception innerException)
        : base(message, innerException)
    { }
    #endregion
}
