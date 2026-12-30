using System;

namespace Uia.DriverServer.Models;

/// <summary>
/// Reports that Windows did not accept every keyboard or mouse event of a request.
/// </summary>
/// <remarks>
/// The usual causes are a locked desktop and another program that blocks input. The error handling middleware
/// answers it with 500 and the message, so the caller learns that the input is incomplete.
/// </remarks>
public class NativeInputException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NativeInputException"/> class.
    /// </summary>
    public NativeInputException()
    { }

    /// <summary>
    /// Initializes a new instance of the <see cref="NativeInputException"/> class with an explanation.
    /// </summary>
    /// <param name="message">What Windows refused and how far the request came.</param>
    public NativeInputException(string message)
        : base(message)
    { }

    /// <summary>
    /// Initializes a new instance of the <see cref="NativeInputException"/> class with the failure that caused it.
    /// </summary>
    /// <param name="message">What Windows refused and how far the request came.</param>
    /// <param name="innerException">The failure that stopped the request.</param>
    public NativeInputException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
