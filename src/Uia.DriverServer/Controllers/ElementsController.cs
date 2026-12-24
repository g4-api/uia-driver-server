/*
 * CHANGE LOG - keep only last 5 threads
 * 
 * RESOURCES
 * https://www.w3.org/TR/webdriver/#elements
 */
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

using System.Linq;
using System.Net.Mime;

using Uia.DriverServer.Domain;
using Uia.DriverServer.Extensions;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Controllers
{
    /// <summary>
    /// Controller for handling element-related actions in UI Automation.
    /// </summary>
    /// <param name="domain">The UIA domain interface.</param>
    [Produces(MediaTypeNames.Application.Json)]
    [Route("wd/hub"), Route("/")]
    [ApiController]
    [SwaggerTag(
        description: "Controller for UI Automation element-related actions",
        externalDocsUrl: "https://www.w3.org/TR/webdriver/#elements")]
    public class ElementsController(IUiaDomain domain) : ControllerBase
    {
        // Initialize the UIA domain interface
        private readonly IUiaDomain _domain = domain;

        // POST /wd/hub/session/{session}/element/{element}/clear
        // POST /session/{session}/element/{element}/clear
        [HttpPost]
        [Route("session/{session}/element/{element}/clear")]
        [SwaggerOperation(
            Summary = "Clears the value of the specified element in the given session.",
            Description = "Performs a clear action on the element identified by the given session and element IDs, effectively clearing its value.",
            Tags = ["Elements", "Interaction"])]
        [SwaggerResponse(200, "Clear action invoked successfully.")]
        [SwaggerResponse(404, "The element is stale and cannot be found.")]
        [SwaggerResponse(500, "Internal server error. An error occurred while attempting to clear the element.")]
        public IActionResult ClearValue(
            [SwaggerParameter(Description = "The unique identifier for the session in which the element will be cleared.")] string session,
            [SwaggerParameter(Description = "The unique identifier for the element to be cleared.")] string element)
        {
            // Retrieve the element using the domain's elements repository
            var elementModel = _domain.ElementsRepository.GetElement(session, element);

            // Check if the element is stale
            if (elementModel == default)
            {
                // Return a not found response if the element is stale
                return NotFound(WebDriverResponseModel.NewStaleReferenceResponse(session));
            }

            // Invoke the clear action on the element
            elementModel.UIAutomationElement.ClearValue();

            // Return an OK response indicating the clear action was successful
            return new JsonResult(new WebDriverResponseModel())
            {
                StatusCode = StatusCodes.Status200OK
            };
        }

        // POST /wd/hub/session/{session}/element
        // POST /session/{session}/element
        [HttpPost]
        [Route("session/{session}/element")]
        [SwaggerOperation(
            Summary = "Finds an element in the specified session using the provided locator strategy.",
            Description = "Uses the locator strategy to find an element in the session identified by the given session ID.",
            Tags = ["Elements", "Retrieval"])]
        [SwaggerResponse(200, "Element found successfully.", typeof(object))]
        [SwaggerResponse(400, "Invalid request. The locator strategy model is not valid.")]
        [SwaggerResponse(404, "Element not found. The session ID or locator strategy provided does not match any element.")]
        [SwaggerResponse(500, "Internal server error. An unexpected error occurred while attempting to find the element.")]
        public IActionResult FindElement(
            [SwaggerParameter(Description = "The unique identifier for the session in which the element will be found.")] string session,
            [SwaggerRequestBody(Description = "The locator strategy model containing the strategy to find the element.")] LocationStrategyModel locator)
        {
            // Find the element from the session root and keep the cause of a rejected lookup
            var (statusCode, elementModel, reason) = _domain.ElementsRepository.ResolveElement(
                session,
                element: string.Empty,
                locationStrategy: locator
            );

            // Check if the element was not found
            if (statusCode == StatusCodes.Status404NotFound || elementModel == null)
            {
                // Return a not found response that names the cause when the XPath engine reported one
                var response = WebDriverResponseModel.NewElementNotFoundResponse(
                    locationStrategy: locator,
                    session,
                    reason
                );

                return NotFound(response);
            }

            // Prepare the response value containing the element reference
            var value = WebDriverResponseModel.NewElementResponse(session, elementModel.Id);

            // Return the result as JSON with the appropriate status code
            return new JsonResult(value)
            {
                StatusCode = statusCode
            };
        }

        // POST /wd/hub/session/{session}/element/{element}/element
        // POST /session/{session}/element/{element}/element
        [HttpPost]
        [Route("session/{session}/element/{element}/element")]
        [SwaggerOperation(
            Summary = "Finds an element within the specified element in the given session using the provided locator strategy.",
            Description = "Uses the locator strategy to find an element within the parent element identified by the given session and element IDs.",
            Tags = ["Elements", "Retrieval"])]
        [SwaggerResponse(200, "Element found successfully.", typeof(WebDriverResponseModel))]
        [SwaggerResponse(400, "Invalid request. The locator strategy model is not valid.")]
        [SwaggerResponse(404, "Element not found. The session ID, parent element ID, or locator strategy provided does not match any element.")]
        [SwaggerResponse(500, "Internal server error. An error occurred while attempting to find the element.")]
        public IActionResult FindElement(
            [SwaggerParameter(Description = "The unique identifier for the session.")] string session,
            [SwaggerParameter(Description = "The unique identifier for the parent element within which to find the target element.")] string element,
            [SwaggerRequestBody(Description = "The locator strategy model containing the strategy to find the element.")] LocationStrategyModel locator)
        {
            // Find the element below the parent element and keep the cause of a rejected lookup
            var (statusCode, elementModel, reason) = _domain.ElementsRepository.ResolveElement(
                session,
                element,
                locationStrategy: locator
            );

            // Check if the element was not found
            if (statusCode == StatusCodes.Status404NotFound || elementModel == null)
            {
                // Return a not found response that names the cause when the XPath engine reported one
                var response = WebDriverResponseModel.NewElementNotFoundResponse(
                    locationStrategy: locator,
                    session,
                    reason
                );

                return NotFound(response);
            }

            // Prepare the response value containing the element reference
            var value = WebDriverResponseModel.NewElementResponse(session, elementModel.Id);

            // Return the result as JSON with the appropriate status code
            return new JsonResult(value)
            {
                StatusCode = statusCode
            };
        }

        // POST /wd/hub/session/{session}/elements
        // POST /session/{session}/elements
        [HttpPost]
        [Route("session/{session}/elements")]
        [SwaggerOperation(
            Summary = "Finds elements in the specified session using the provided locator strategy.",
            Description = "Uses the locator strategy to find elements in the session identified by the given session ID.",
            Tags = ["Elements", "Retrieval"])]
        [SwaggerResponse(200, "Elements found successfully.", typeof(object))]
        [SwaggerResponse(400, "Invalid request. The locator strategy model is not valid.")]
        [SwaggerResponse(404, "Session not found. The session ID provided does not exist.")]
        [SwaggerResponse(500, "Internal server error. An unexpected error occurred while attempting to find the elements.")]
        public IActionResult FindElements(
            [SwaggerParameter(Description = "The unique identifier for the session in which the elements will be found.")] string session,
            [SwaggerRequestBody(Description = "The locator strategy model containing the strategy to find the elements.")] LocationStrategyModel locator)
        {
            // Find elements using the provided session and locator strategy
            var elementModels = _domain.ElementsRepository.FindElements(session, locator);

            // Initialize a list of element IDs found in the session
            var ids = elementModels.Select(i => i.Id);

            // Create a response model containing the session ID and the list of found element IDs
            var value = WebDriverResponseModel.NewElementsResponse(session, ids: !ids.Any() ? [] : ids);

            // Return the response as a JSON result with status code 200
            return new JsonResult(value)
            {
                StatusCode = 200
            };
        }

        // POST /wd/hub/session/{session}/element/{element}/elements
        // POST /session/{session}/element/{element}/elements
        [HttpPost]
        [Route("session/{session}/element/{element}/elements")]
        [SwaggerOperation(
            Summary = "Finds elements within the specified element in the given session using the provided locator strategy.",
            Description = "Uses the locator strategy to find elements within the parent element identified by the given session and element IDs.",
            Tags = ["Elements", "Retrieval"])]
        [SwaggerResponse(200, "Elements found successfully.", typeof(WebDriverResponseModel))]
        [SwaggerResponse(400, "Invalid request. The locator strategy model is not valid.")]
        [SwaggerResponse(404, "Session not found. The session ID provided does not exist.")]
        [SwaggerResponse(500, "Internal server error. An error occurred while attempting to find the elements.")]
        public IActionResult FindElements(
            [SwaggerParameter(Description = "The unique identifier for the session.")] string session,
            [SwaggerParameter(Description = "The unique identifier for the parent element within which to find the target elements.")] string element,
            [SwaggerRequestBody(Description = "The locator strategy model containing the strategy to find the elements.")] LocationStrategyModel locator)
        {
            // Find elements using the provided session, parent element, and locator strategy
            var elementModels = _domain.ElementsRepository.FindElements(session, element, locator);

            // Initialize a list of element IDs found in the session
            var ids = elementModels.Select(i => i.Id);

            // Create a response model containing the session ID and the list of found element IDs
            var value = WebDriverResponseModel.NewElementsResponse(session, ids: !ids.Any() ? [] : ids);

            // Return the response as a JSON result with status code 200
            return new JsonResult(value)
            {
                StatusCode = 200
            };
        }

        // POST /wd/hub/session/{session}/element/{element}/click
        // POST /session/{session}/element/{element}/click
        [HttpGet]
        [Route("session/{session}/element/{element}/attribute/{name}")]
        [SwaggerOperation(
            Summary = "Gets the specified attribute of the specified element in the given session.",
            Description = "Retrieves the value of the attribute identified by the given session, element, and attribute name.",
            Tags = ["Elements", "State"])]
        [SwaggerResponse(200, "Element attribute retrieved successfully.", typeof(WebDriverResponseModel))]
        [SwaggerResponse(404, "The element is stale and cannot be found.")]
        [SwaggerResponse(500, "Internal server error. An error occurred while retrieving the element attribute.")]
        public IActionResult GetElementAttribute(
            [SwaggerParameter(Description = "The unique identifier for the session in which the element's attribute will be retrieved.")] string session,
            [SwaggerParameter(Description = "The unique identifier for the element whose attribute will be retrieved.")] string element,
            [SwaggerParameter(Description = "The name of the attribute to retrieve.")] string name)
        {
            // Retrieve the element attribute using the domain's elements repository
            var (statusCode, text) = _domain.ElementsRepository.GetElementAttribute(session, element, name);

            // Check if the element is stale
            if (statusCode == StatusCodes.Status404NotFound)
            {
                // Return a not found response if the element is stale
                return NotFound(WebDriverResponseModel.NewStaleReferenceResponse(session));
            }

            // Prepare the response value containing the element's attribute
            var value = new WebDriverResponseModel
            {
                Session = session,
                Value = text
            };

            // Return the result as JSON with the appropriate status code
            return new JsonResult(value)
            {
                StatusCode = statusCode
            };
        }

        // GET /wd/hub/session/{session}/element/{element}/text
        // GET /session/{session}/element/{element}/text
        [HttpGet]
        [Route("session/{session}/element/{element}/text")]
        [SwaggerOperation(
            Summary = "Gets the text of the specified element in the given session.",
            Description = "Retrieves the text content of the element identified by the given session and element IDs.",
            Tags = ["Elements", "State"])]
        [SwaggerResponse(200, "Element text retrieved successfully.", typeof(WebDriverResponseModel))]
        [SwaggerResponse(404, "The element is stale and cannot be found.")]
        [SwaggerResponse(500, "Internal server error. An error occurred while retrieving the element text.")]
        public IActionResult GetElementText(
            [SwaggerParameter(Description = "The unique identifier for the session in which the element's text will be retrieved.")] string session,
            [SwaggerParameter(Description = "The unique identifier for the element whose text will be retrieved.")] string element)
        {
            // Retrieve the element text using the domain's elements repository
            var (statusCode, text) = _domain
                .ElementsRepository
                .GetElementText(session, element);

            // Check if the element is stale
            if (statusCode == StatusCodes.Status404NotFound)
            {
                // Return a not found response if the element is stale
                return NotFound(WebDriverResponseModel.NewStaleReferenceResponse(session));
            }

            // Prepare the response value containing the element's text
            var value = new WebDriverResponseModel
            {
                Value = text
            };

            // Return the result as JSON with the appropriate status code
            return new JsonResult(value)
            {
                StatusCode = statusCode
            };
        }

        // POST /wd/hub/session/{session}/element/{element}/click
        // POST /session/{session}/element/{element}/click
        [HttpPost]
        [Route("session/{session}/element/{element}/click")]
        [SwaggerOperation(
            Summary = "Invokes a click action on the specified element in the given session.",
            Description = "Performs a click action on the element identified by the given session and element IDs.",
            Tags = ["Elements", "Interaction"])]
        [SwaggerResponse(200, "Click action invoked successfully.")]
        [SwaggerResponse(404, "The element is stale and cannot be found.")]
        [SwaggerResponse(500, "Internal server error. An error occurred while attempting to click the element.")]
        public IActionResult InvokeClick(
            [SwaggerParameter(Description = "The unique identifier for the session in which the element will be clicked.")] string session,
            [SwaggerParameter(Description = "The unique identifier for the element to be clicked.")] string element)
        {
            // Retrieve the element using the domain's elements repository
            var elementModel = _domain.ElementsRepository.GetElement(session, element);

            // Check if the element is stale
            if (elementModel == default)
            {
                // Return a not found response if the element is stale
                return NotFound(WebDriverResponseModel.NewStaleReferenceResponse(session));
            }

            // Click an element that has no UI Automation object, such as an OCR or coordinates element,
            // through its screen location; all other elements keep the pattern-based invoke.
            if (elementModel.UIAutomationElement == null)
            {
                SendPointClick(domain: _domain, session, elementModel);
            }
            else
            {
                elementModel.UIAutomationElement.Invoke();
            }

            // Return an OK response indicating the click action was successful
            return new JsonResult(new WebDriverResponseModel())
            {
                StatusCode = StatusCodes.Status200OK
            };
        }

        // POST /wd/hub/session/{session}/element/{element}/value
        // POST /session/{session}/element/{element}/value
        [HttpPost]
        [Route("session/{session}/element/{element}/value")]
        [SwaggerOperation(
            Summary = "Sets the value of the specified element in the given session.",
            Description = "Updates the value of the element identified by the given session and element IDs with the provided data.",
            Tags = ["Elements", "Interaction"])]
        [SwaggerResponse(200, "Element value set successfully.")]
        [SwaggerResponse(400, "Invalid request. The data does not contain a valid 'text' property.")]
        [SwaggerResponse(404, "The element is stale and cannot be found.")]
        [SwaggerResponse(500, "Internal server error. An error occurred while attempting to set the element value.")]
        public IActionResult SetValue(
            [SwaggerParameter(Description = "The unique identifier for the session in which the element's value will be set.")] string session,
            [SwaggerParameter(Description = "The unique identifier for the element whose value will be set.")] string element,
            [SwaggerRequestBody(Description = "The data containing the value to set, including the 'text' key with the value to be set.")] TextInputModel textData)
        {
            // Retrieve the element using the domain's elements repository
            var elementModel = _domain.ElementsRepository.GetElement(session, element);

            // Check if the element is stale; an element with neither a UI Automation object nor a screen
            // location has nothing to receive the text
            var isLocationMissing = elementModel?.Rectangle == null && elementModel?.ClickablePoint == null;
            var isStale = elementModel == null || (elementModel.UIAutomationElement == null && isLocationMissing);

            if (isStale)
            {
                // Return a not found response if the element is stale
                return NotFound(WebDriverResponseModel.NewStaleReferenceResponse(session));
            }

            // Type into an element that has no UI Automation object, such as an OCR or coordinates element,
            // by focusing its screen location with a click and then sending the text as keyboard input
            if (elementModel.UIAutomationElement == null)
            {
                SendPointClick(domain: _domain, session, elementModel);
                SendPointKeys(domain: _domain, session, textData);
            }
            else
            {
                // Set the value of the element
                elementModel.UIAutomationElement.SendKeys($"{textData.Text}");
            }

            // Return an OK response indicating the value was set successfully
            return new JsonResult(new WebDriverResponseModel())
            {
                StatusCode = StatusCodes.Status200OK
            };
        }

        // Sends a native mouse click to the screen location of an element that has no UI Automation object.
        // An explicit clickable point wins; otherwise the click lands on the center of the element rectangle.
        // The cursor is moved as a side effect; an element with no location is left untouched.
        private static void SendPointClick(IUiaDomain domain, string session, UiaElementModel elementModel)
        {
            // Resolve the location first so an element without one causes no cursor movement.
            var point = elementModel.ClickablePoint;
            if (point == null && elementModel.Rectangle != null)
            {
                point = elementModel.GetClickablePoint(align: "MiddleCenter");
            }

            if (point == null)
            {
                return;
            }

            // Click through the session's automation object, the same path the User32 click endpoints use.
            var sessionModel = domain.SessionsRepository.GetSession(id: session).Session;
            sessionModel.Automation.SendNativeClick(point);
        }

        // Sends text as native keyboard input to whichever control currently holds the focus.
        // The request options are honored when supplied; otherwise the en-US layout is used, because the
        // keyboard routine requires a layout. The caller-owned request model is not mutated.
        private static void SendPointKeys(IUiaDomain domain, string session, TextInputModel textData)
        {
            // Build a complete keyboard request so a W3C payload without options still types the text.
            var options = textData.Options ?? new User32KeyboardInputOptions();
            var keyboardLayout = options.KeyboardLayout ?? User32KeyboardInputOptions.KeyboardLayouts.EnglishUnitedStates;
            var keysData = new TextInputModel
            {
                Options = new User32KeyboardInputOptions
                {
                    Delay = options.Delay,
                    KeyboardLayout = keyboardLayout,
                    StickyKeys = options.StickyKeys
                },
                Text = $"{textData.Text}"
            };

            // Type through the session's automation object, the same path the User32 value endpoint uses.
            var sessionModel = domain.SessionsRepository.GetSession(id: session).Session;
            domain.SessionsRepository.SendUser32Keys(automation: sessionModel.Automation, textData: keysData);
        }
    }
}
