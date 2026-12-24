/*
 * CHANGE LOG - keep only last 5 threads
 * 
 * RESSOURCES
 */
using System.Collections.Generic;

namespace Uia.DriverServer.Models
{
    /// <summary>
    /// Represents the response model for WebDriver operations.
    /// </summary>
    public class WebDriverResponseModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WebDriverResponseModel"/> class.
        /// </summary>
        public WebDriverResponseModel()
        { }

        /// <summary>
        /// Initializes a new instance of the <see cref="WebDriverResponseModel"/> class with the specified session and value.
        /// </summary>
        /// <param name="session">The session identifier.</param>
        public WebDriverResponseModel(string session)
            : this(session, new Dictionary<string, object>())
        { }

        /// <summary>
        /// Initializes a new instance of the <see cref="WebDriverResponseModel"/> class with the specified session and value.
        /// </summary>
        /// <param name="session">The session identifier.</param>
        /// <param name="value">The value of the response.</param>
        public WebDriverResponseModel(string session, object value)
        {
            // Set the session identifier and the response value
            Session = session;
            Value = value;
        }

        /// <summary>
        /// Gets or sets the session identifier.
        /// </summary>
        /// <value>The unique identifier for the session.</value>
        public string Session { get; set; }

        /// <summary>
        /// Gets or sets the value of the response.
        /// </summary>
        /// <value>The value returned by the WebDriver operation.</value>
        public object Value { get; set; } = new Dictionary<string, object>();

        /// <summary>
        /// Creates a new WebDriver response model indicating that an element was not found.
        /// </summary>
        /// <param name="locationStrategy">The location strategy used to find the element.</param>
        /// <param name="session">The session identifier.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the error response.</returns>
        public static WebDriverResponseModel NewElementNotFoundResponse(LocationStrategyModel locationStrategy, string session)
        {
            // Report a plain miss, which has no cause beyond the locator itself.
            return NewElementNotFoundResponse(locationStrategy, session, reason: string.Empty);
        }

        /// <summary>
        /// Creates a new WebDriver response model indicating that an element was not found, with the cause.
        /// </summary>
        /// <param name="locationStrategy">The location strategy used to find the element.</param>
        /// <param name="session">The session identifier.</param>
        /// <param name="reason">Why the lookup failed, such as an XPath syntax error. Empty for a plain miss.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the error response.</returns>
        public static WebDriverResponseModel NewElementNotFoundResponse(
            LocationStrategyModel locationStrategy,
            string session,
            string reason
        )
        {
            // Keep the established message first, because clients and people search for that text.
            var selector = $"{{\"method\": \"{locationStrategy.Using}\", \"selector\":\"{locationStrategy.Value}\"}}";
            var message = $"Unable to locate element: {selector}";

            // Append the cause only when the engine reported one, so a plain miss keeps its exact wording.
            if (!string.IsNullOrEmpty(value: reason))
            {
                message = $"{message}. Reason: {reason}";
            }

            var error = new WebDriverErrorModel
            {
                Error = "no such element",
                Message = message
            };

            // Create the response model containing the error and the session ID
            return new WebDriverResponseModel
            {
                Session = session,
                Value = error
            };
        }

        /// <summary>
        /// Creates a new WebDriver response model for a request with a value the server cannot accept.
        /// </summary>
        /// <param name="message">What is wrong with the value and which values are accepted.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the error response.</returns>
        public static WebDriverResponseModel NewInvalidArgumentResponse(string message)
        {
            // Use the W3C error code for a malformed command argument.
            var error = new WebDriverErrorModel
            {
                Error = "invalid argument",
                Message = message
            };

            // No session exists yet when a new-session request is rejected, so the response names none.
            return new WebDriverResponseModel
            {
                Value = error
            };
        }

        /// <summary>
        /// Creates a new WebDriver response model for a located element.
        /// </summary>
        /// <param name="session">The session identifier.</param>
        /// <param name="id">The unique identifier of the located element.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the response with the element reference.</returns>
        public static WebDriverResponseModel NewElementResponse(string session, string id)
        {
            // Create the response model containing the session ID and the element reference
            return new WebDriverResponseModel
            {
                Session = session,
                Value = new Dictionary<string, string>
                {
                    [ElementProperties.ElementReference] = id
                }
            };
        }

        /// <summary>
        /// Creates a new WebDriver response model for multiple located elements.
        /// </summary>
        /// <param name="session">The session identifier.</param>
        /// <param name="ids">The unique identifiers of the located elements.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the response with the list of element references.</returns>
        public static WebDriverResponseModel NewElementsResponse(string session, IEnumerable<string> ids)
        {
            // Initialize a list to store the element references
            var elements = new List<Dictionary<string, string>>();

            // Iterate through each id and create a dictionary entry for the element reference
            foreach (var id in ids)
            {
                elements.Add(new Dictionary<string, string>
                {
                    [ElementProperties.ElementReference] = id
                });
            }

            // Create the response model containing the session ID and the list of element references
            return new WebDriverResponseModel
            {
                Session = session,
                Value = elements
            };
        }

        /// <summary>
        /// Creates a new WebDriver response model indicating an invalid session error.
        /// </summary>
        /// <param name="session">The session identifier.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the invalid session error response.</returns>
        public static WebDriverResponseModel NewInvalidSessionResponse(string session)
        {
            // Create the error model indicating that the session ID is invalid
            var error = new WebDriverErrorModel
            {
                Error = "invalid session id",
                Message = $"The session ID provided is invalid. The session might have been closed or does not exist. (Session info: UiaDriver={session})"
            };

            // Create the response model containing the error and the session ID
            return new WebDriverResponseModel
            {
                Session = session,
                Value = error
            };
        }

        /// <summary>
        /// Creates a new WebDriver response model indicating a stale element reference error.
        /// </summary>
        /// <param name="session">The session identifier.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the stale reference error response.</returns>
        public static WebDriverResponseModel NewStaleReferenceResponse(string session)
        {
            // Create the error model indicating that the element is not attached to the application document
            var error = new WebDriverErrorModel
            {
                Error = "stale element reference",
                Message = $"Stale element reference: element is not attached to the application document (Session info: UiaDriver={session})"
            };

            // Create the response model containing the error and the session ID
            return new WebDriverResponseModel
            {
                Session = session,
                Value = error
            };
        }

        /// <summary>
        /// Creates a new WebDriver response model indicating an unsupported operation error.
        /// </summary>
        /// <param name="session">The session identifier.</param>
        /// <returns>A <see cref="WebDriverResponseModel"/> representing the unsupported operation error response.</returns>
        public static WebDriverResponseModel NewUnsupportedOperationResponse(string session)
        {
            // Create the error model indicating that the operation is unsupported
            var error = new WebDriverErrorModel
            {
                Error = "unsupported operation",
                Message = $"The requested operation is not supported. (Session info: UiaDriver={session})"
            };

            // Create the response model containing the error and the session ID
            return new WebDriverResponseModel
            {
                Session = session,
                Value = error
            };
        }
    }
}
