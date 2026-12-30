namespace Uia.DriverServer.Models
{
    /// <summary>
    /// A class representing the options for text input operation.
    /// </summary>
    public class User32KeyboardInputOptions
    {
        /// <summary>
        /// The pause, in milliseconds, used between keys when a request sets no delay.
        /// </summary>
        /// <remarks>It gives a slow application time to process each key.</remarks>
        public const int DefaultDelay = 100;

        /// <summary>
        /// The longest pause, in milliseconds, a request can set between keys.
        /// </summary>
        /// <remarks>
        /// One request at a time can use the keyboard, so a longer pause blocks every other session.
        /// </remarks>
        public const int MaxDelay = 60_000;

        /// <summary>
        /// Gets or sets the delay between each key press, in milliseconds.
        /// </summary>
        /// <remarks>
        /// <c>0</c> means no pause. A missing value uses <see cref="DefaultDelay"/>. A negative value, or a value
        /// above <see cref="MaxDelay"/>, is rejected.
        /// </remarks>
        public int? Delay { get; set; }

        /// <summary>
        /// Gets or sets the keyboard layout to use for the scan codes.
        /// </summary>
        /// <remarks>A missing value uses <see cref="KeyboardLayouts.EnglishUnitedStates"/>.</remarks>
        public string KeyboardLayout { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether keys are being held down first and then released.
        /// </summary>
        public bool StickyKeys { get; set; }

        /// <summary>
        /// Provides a set of constants representing various keyboard layouts.
        /// </summary>
        public static class KeyboardLayouts
        {
            /// <summary>
            /// Represents the US English keyboard layout.
            /// </summary>
            public const string EnglishUnitedStates = "en-US";

            /// <summary>
            /// Represents the Hebrew Standard keyboard layout.
            /// </summary>
            public const string HebrewStandard = "he-IL";
        }
    }
}
