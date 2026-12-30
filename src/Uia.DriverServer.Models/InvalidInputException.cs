using System;

namespace Uia.DriverServer.Models;

/// <summary>
/// Reports an input request the driver cannot accept, such as an unknown key name or a negative delay.
/// </summary>
/// <remarks>
/// The driver throws it before any key or button is pressed, so a rejected request never changes the input state of
/// the computer. The error handling middleware answers it with 400 and the W3C error <c>invalid argument</c>.
/// </remarks>
/// <param name="message">What is wrong with the request and which values are accepted.</param>
public class InvalidInputException(string message) : Exception(message)
{
}
