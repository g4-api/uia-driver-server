using Uia.DriverServer.Marshals.Models;

namespace Uia.DriverServer.Extensions;

/// <summary>
/// Holds the native inputs that press one key and the native inputs that release it.
/// </summary>
/// <param name="Down">The inputs that press the key, including a modifier such as Shift when the character needs one.</param>
/// <param name="Up">The inputs that release the same keys in reverse order.</param>
public sealed record KeyStroke(Input[] Down, Input[] Up);
