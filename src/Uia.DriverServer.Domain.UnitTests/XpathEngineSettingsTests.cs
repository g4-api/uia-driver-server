using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Collections.Generic;
using System.Text.Json;

using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain.UnitTests
{
    [TestClass]
    [TestCategory("XpathEngine")]
    [TestCategory("UnitTest")]
    public sealed class XpathEngineSettingsTests
    {
        #region *** Data Set ***
        [DataRow("Legacy", XpathEngines.Legacy)]
        [DataRow("legacy", XpathEngines.Legacy)]
        [DataRow("Xpath3", XpathEngines.Xpath3)]
        [DataRow("XPATH3", XpathEngines.Xpath3)]
        [DataRow("xpath", null)]
        [DataRow("", null)]
        [DataRow(null, null)]
        #endregion
        [TestMethod(DisplayName = "Verify that an engine name is matched in any letter case and that an unknown " +
            "name matches no engine.")]
        public void FindEngineTest(string name, string expected)
        {
            // Act: look the name up among the supported engines.
            var actual = XpathEngines.FindEngine(name);

            // Assert: a known name returns its constant, and any other value returns null.
            Assert.AreEqual(expected, actual);
        }

        [TestMethod(DisplayName = "Verify that a not-found response keeps its established message when the " +
            "lookup has no cause.")]
        public void NewElementNotFoundResponseTest()
        {
            // Arrange: the locator of a lookup that matched nothing.
            var locator = NewLocator();

            // Act: build the response of a plain miss.
            var response = WebDriverResponseModel.NewElementNotFoundResponse(locator, session: "1");
            var error = (WebDriverErrorModel)response.Value;

            // Assert: the message is the text clients and people already know, with nothing appended.
            const string Expected = "Unable to locate element: {\"method\": \"xpath\", \"selector\":\"//Button[\"}";
            Assert.AreEqual(expected: "no such element", actual: error.Error);
            Assert.AreEqual(expected: Expected, actual: error.Message);
        }

        [TestMethod(DisplayName = "Verify that a not-found response names the cause after the established " +
            "message.")]
        public void NewElementNotFoundResponseWithReasonTest()
        {
            // Arrange: the locator of a lookup the engine rejected.
            var locator = NewLocator();

            // Act: build the response with the cause the engine reported.
            var response = WebDriverResponseModel.NewElementNotFoundResponse(
                locationStrategy: locator,
                session: "1",
                reason: "Syntax error"
            );
            var error = (WebDriverErrorModel)response.Value;

            // Assert: the error code is unchanged and the cause follows the established message.
            Assert.AreEqual(expected: "no such element", actual: error.Error);
            Assert.StartsWith(expectedPrefix: "Unable to locate element: ", value: error.Message);
            Assert.EndsWith(expectedSuffix: ". Reason: Syntax error", value: error.Message);
        }

        #region *** Data Set ***
        [DataRow("Legacy", XpathEngines.Legacy)]
        [DataRow("xpath3", XpathEngines.Xpath3)]
        #endregion
        [TestMethod(DisplayName = "Verify that a new session stores a supported XPath engine under its canonical " +
            "name.")]
        public void NewSessionEngineTest(string name, string expected)
        {
            // Arrange: a desktop session request that names the engine.
            var sessions = new Dictionary<string, UiaSessionResponseModel>();
            var logger = NullLogger<SessionsRepository>.Instance;
            var repository = new SessionsRepository(sessions, logger);

            // Act: create the session.
            var (statusCode, _) = repository.NewSession(newSessionModel: NewSessionRequest(name));

            // Assert: the session exists and carries the canonical engine name.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: statusCode);
            Assert.HasCount(expected: 1, collection: sessions);

            foreach (var session in sessions.Values)
            {
                Assert.AreEqual(expected, actual: session.Options.XpathEngine);
            }
        }

        [TestMethod(DisplayName = "Verify that a new session without an XPath engine stores none, so the server " +
            "default applies.")]
        public void NewSessionNoEngineTest()
        {
            // Arrange: a desktop session request that names no engine.
            var sessions = new Dictionary<string, UiaSessionResponseModel>();
            var logger = NullLogger<SessionsRepository>.Instance;
            var repository = new SessionsRepository(sessions, logger);

            // Act: create the session.
            var (statusCode, _) = repository.NewSession(newSessionModel: NewSessionRequest(engine: null));

            // Assert: the session exists and names no engine of its own.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: statusCode);

            foreach (var session in sessions.Values)
            {
                Assert.IsNull(session.Options.XpathEngine);
            }
        }

        [TestMethod(DisplayName = "Verify that a new session with an unknown XPath engine is rejected as an " +
            "invalid argument and creates no session.")]
        public void NewSessionUnknownEngineTest()
        {
            // Arrange: a desktop session request that names an engine the server does not have.
            var sessions = new Dictionary<string, UiaSessionResponseModel>();
            var logger = NullLogger<SessionsRepository>.Instance;
            var repository = new SessionsRepository(sessions, logger);

            // Act: create the session.
            var (statusCode, entity) = repository.NewSession(newSessionModel: NewSessionRequest(engine: "Xpath2"));
            var error = (WebDriverErrorModel)((WebDriverResponseModel)entity).Value;

            // Assert: the request is rejected with the W3C error code, names the value and creates no session.
            Assert.AreEqual(expected: StatusCodes.Status400BadRequest, actual: statusCode);
            Assert.AreEqual(expected: "invalid argument", actual: error.Error);
            Assert.Contains(substring: "Xpath2", value: error.Message);
            Assert.IsEmpty(sessions);
        }

        // Creates the locator strategy the response tests report on.
        private static LocationStrategyModel NewLocator()
        {
            // Name the strategy and the value, because both appear in the response message.
            return new LocationStrategyModel
            {
                Using = LocationStrategyModel.Xpath,
                Value = "//Button["
            };
        }

        // Creates a new-session request for a desktop session. A null engine leaves the option out of the request.
        private static NewSessionModel NewSessionRequest(string engine)
        {
            // Send the options as JSON, the form the HTTP layer hands them to the repository.
            var options = engine == null
                ? JsonSerializer.SerializeToElement(new { })
                : JsonSerializer.SerializeToElement(new { xpathEngine = engine });
            var capabilities = new NewSessionModel.CapabilitiesModel();
            capabilities.AlwaysMatch[UiaCapabilities.Options] = options;

            return new NewSessionModel
            {
                Capabilities = capabilities
            };
        }
    }
}
