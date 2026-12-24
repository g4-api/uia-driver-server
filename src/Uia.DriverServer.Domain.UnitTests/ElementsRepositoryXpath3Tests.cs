using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Collections.Generic;
using System.Linq;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Models;

using UIAutomationClient;

namespace Uia.DriverServer.Domain.UnitTests
{
    [TestClass]
    [TestCategory("ElementsRepository")]
    [TestCategory("UnitTest")]
    public sealed class ElementsRepositoryXpath3Tests
    {
        // A locator the XPath compiler rejects, because its predicate is never closed.
        private const string InvalidLocator = "//Button[";

        [TestMethod(DisplayName = "Verify that a screen-point locator keeps its own handler in an Xpath3 session.")]
        public void FindElementCoordsTest()
        {
            // Arrange: a session on the Xpath3 engine, which has no screen-point syntax of its own.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve a fixed point on the screen.
            var locator = NewLocator("coords(10,20)");
            var (status, element) = repository.FindElement(session.SessionId, locator);

            // Assert: the point is returned as a virtual element, exactly as the original engine returns it.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.AreEqual(expected: 10, actual: element.ClickablePoint.X);
            Assert.AreEqual(expected: 20, actual: element.ClickablePoint.Y);
        }

        [TestMethod(DisplayName = "Verify that a lone current-element step returns the cached element with its " +
            "own id in an Xpath3 session.")]
        public void FindElementCurrentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve the current element below the cached child.
            var (status, element) = repository.FindElement(
                session.SessionId,
                child.Id,
                NewLocator(".")
            );

            // Assert: the request succeeds and returns the cached element, not a new copy.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.AreEqual(expected: child.Id, actual: element.Id);
        }

        [TestMethod(DisplayName = "Verify that a current-element step without a cached element is a bad request " +
            "with a cause in an Xpath3 session.")]
        public void FindElementCurrentStepWithoutContextTest()
        {
            // Arrange: a session with no cached element, so the step has no element to keep.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve the current element at session level.
            var (status, element, reason) = repository.ResolveElement(
                session: session.SessionId,
                element: string.Empty,
                locationStrategy: NewLocator(".")
            );

            // Assert: the request is rejected, no element is returned and the cause is named.
            Assert.AreEqual(expected: StatusCodes.Status400BadRequest, actual: status);
            Assert.IsNull(element);
            Assert.IsFalse(string.IsNullOrEmpty(reason));
        }

        [TestMethod(DisplayName = "Verify that a current-element step before a parent step resolves the parent " +
            "in an Xpath3 session.")]
        public void FindElementCurrentThenParentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: keep the child, then move to its parent.
            var (status, element) = repository.FindElement(
                session.SessionId,
                child.Id,
                NewLocator("./..")
            );

            // Assert: the request succeeds and the result is the desktop that owns the child.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.IsTrue(IsDesktop(element));
        }

        [TestMethod(DisplayName = "Verify that a current-element step before a selector resolves below the " +
            "cached element in an Xpath3 session.")]
        public void FindElementCurrentThenSelectorTest()
        {
            // Arrange: cache the desktop as context and pick a named top-level window to search for.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);
            var desktop = CacheElement(session, new CUIAutomation8().GetRootElement());
            var name = GetWindowName();
            Assert.IsNotNull(name, "The desktop has no named top-level window to search for.");

            // Act: resolve the window through the current element of the desktop.
            var locator = NewLocator($"./Window[@Name='{name}']");
            var (status, element) = repository.FindElement(session.SessionId, desktop.Id, locator);

            // Assert: the request succeeds and the result is the window with the requested name.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.AreEqual(expected: name, actual: element.UIAutomationElement.CurrentName);
        }

        [TestMethod(DisplayName = "Verify that a desktop path finds a window from any cached element in an " +
            "Xpath3 session.")]
        public void FindElementDesktopPathTest()
        {
            // Arrange: cache the first desktop child, which is not the element the locator starts from.
            var (repository, session, child) = NewContext(sessionEngine: XpathEngines.Xpath3);
            var name = GetWindowName();
            Assert.IsNotNull(name, "The desktop has no named top-level window to search for.");

            // Act: resolve the window from the desktop while the request names the cached child.
            var locator = NewLocator($"/Desktop/Window[@Name='{name}']");
            var (status, element) = repository.FindElement(session.SessionId, child.Id, locator);

            // Assert: the desktop prefix wins over the cached element and the named window is returned.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.AreEqual(expected: name, actual: element.UIAutomationElement.CurrentName);
        }

        [TestMethod(DisplayName = "Verify that a grouped position, which only XPath 3.1 supports, selects one " +
            "window in an Xpath3 session.")]
        public void FindElementGroupedPositionTest()
        {
            // Arrange: pick a named top-level window to search for.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);
            var name = GetWindowName();
            Assert.IsNotNull(name, "The desktop has no named top-level window to search for.");

            // Act: take the first window of the whole selection, a form with a predicate after parentheses.
            var locator = NewLocator($"(/Desktop/Window[contains(@Name, '{name}')])[1]");
            var (status, element) = repository.FindElement(session.SessionId, locator);

            // Assert: the request succeeds, the result carries the name and it is cached in the session.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.Contains(substring: name, value: element.UIAutomationElement.CurrentName);
            Assert.IsTrue(session.Elements.ContainsKey(element.Id));
        }

        [TestMethod(DisplayName = "Verify that an invalid XPath is reported as not found with its cause in an " +
            "Xpath3 session.")]
        public void FindElementInvalidXpathTest()
        {
            // Arrange: a session on the Xpath3 engine.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve a locator the XPath compiler rejects.
            var (status, element, reason) = repository.ResolveElement(
                session: session.SessionId,
                element: string.Empty,
                locationStrategy: NewLocator(InvalidLocator)
            );

            // Assert: the lookup is reported as not found, so a waiting client keeps waiting, and names the cause.
            Assert.AreEqual(expected: StatusCodes.Status404NotFound, actual: status);
            Assert.IsNull(element);
            Assert.IsFalse(string.IsNullOrEmpty(reason));
        }

        [TestMethod(DisplayName = "Verify that an OCR locator keeps its own handler in an Xpath3 session.")]
        public void FindElementOcrTest()
        {
            // Arrange: a session on the Xpath3 engine, where "ocr(...)" would be an unknown XPath function.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve text that is not on the screen.
            var (_, element, reason) = repository.ResolveElement(
                session: session.SessionId,
                element: string.Empty,
                locationStrategy: NewLocator("ocr(no-such-text-7f3a9c)")
            );

            // Assert: nothing matches, and no cause is reported because the XPath engine never saw the locator.
            Assert.IsNull(element);
            Assert.AreEqual(expected: string.Empty, actual: reason);
        }

        [TestMethod(DisplayName = "Verify that a parent step returns the parent of the cached element in an " +
            "Xpath3 session.")]
        public void FindElementParentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: move to the parent of the cached child.
            var (status, element) = repository.FindElement(
                session.SessionId,
                child.Id,
                NewLocator("..")
            );

            // Assert: the request succeeds and the result is the desktop that owns the child.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.IsTrue(IsDesktop(element));
        }

        [TestMethod(DisplayName = "Verify that a parent step above the tree root is reported as not found in an " +
            "Xpath3 session.")]
        public void FindElementParentStepAboveRootTest()
        {
            // Arrange: cache the desktop, which is the root of the tree and has no parent.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);
            var desktop = CacheElement(session, new CUIAutomation8().GetRootElement());

            // Act: move to the parent of the tree root.
            var (status, element) = repository.FindElement(
                session.SessionId,
                desktop.Id,
                NewLocator("..")
            );

            // Assert: the request is reported as not found and no element is returned.
            Assert.AreEqual(expected: StatusCodes.Status404NotFound, actual: status);
            Assert.IsNull(element);
        }

        [TestMethod(DisplayName = "Verify that a parent step before a selector searches below the parent in an " +
            "Xpath3 session.")]
        public void FindElementParentThenSelectorTest()
        {
            // Arrange: cache the first desktop child and pick a named top-level window, a sibling of that child.
            var (repository, session, child) = NewContext(sessionEngine: XpathEngines.Xpath3);
            var name = GetWindowName();
            Assert.IsNotNull(name, "The desktop has no named top-level window to search for.");

            // Act: leave the child for the desktop, then resolve the window below the desktop.
            var locator = NewLocator($"../Window[@Name='{name}']");
            var (status, element) = repository.FindElement(session.SessionId, child.Id, locator);

            // Assert: the parent step left the first child and the named window is returned.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.AreEqual(expected: name, actual: element.UIAutomationElement.CurrentName);
        }

        [TestMethod(DisplayName = "Verify that a lone current-element step returns the cached element as the only " +
            "match in an Xpath3 session.")]
        public void FindElementsCurrentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve all matches of the current element below the cached child.
            var elements = repository.FindElements(
                session.SessionId,
                child.Id,
                NewLocator(".")
            ).ToArray();

            // Assert: exactly the cached element is returned, with its own id.
            Assert.HasCount(expected: 1, collection: elements);
            Assert.AreEqual(expected: child.Id, actual: elements[0].Id);
        }

        [TestMethod(DisplayName = "Verify that a current-element step without a cached element returns no matches " +
            "in an Xpath3 session.")]
        public void FindElementsCurrentStepWithoutContextTest()
        {
            // Arrange: a session with no cached element, so the step has no element to keep.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve all matches of the current element at session level.
            var elements = repository.FindElements(session.SessionId, NewLocator("."));

            // Assert: nothing is returned.
            Assert.IsEmpty(elements);
        }

        [TestMethod(DisplayName = "Verify that every match of a desktop path is returned and cached in an Xpath3 " +
            "session.")]
        public void FindElementsDesktopPathTest()
        {
            // Arrange: pick a named top-level window to search for.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);
            var name = GetWindowName();
            Assert.IsNotNull(name, "The desktop has no named top-level window to search for.");

            // Act: resolve every window with that name.
            var locator = NewLocator($"/Desktop/Window[@Name='{name}']");
            var elements = repository.FindElements(session.SessionId, locator).ToArray();

            // Assert: at least one window matched, and every match carries the name and is cached in the session.
            Assert.IsNotEmpty(elements);
            Assert.IsTrue(elements.All(element => element.UIAutomationElement.CurrentName == name));
            Assert.IsTrue(elements.All(element => session.Elements.ContainsKey(element.Id)));
        }

        [TestMethod(DisplayName = "Verify that an invalid XPath returns no matches in an Xpath3 session.")]
        public void FindElementsInvalidXpathTest()
        {
            // Arrange: a session on the Xpath3 engine.
            var (repository, session, _) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve all matches of a locator the XPath compiler rejects.
            var elements = repository.FindElements(session.SessionId, NewLocator(InvalidLocator));

            // Assert: nothing is returned, the answer the driver always gave for a locator it could not use.
            Assert.IsEmpty(elements);
        }

        [TestMethod(DisplayName = "Verify that a parent step returns the parent of the cached element as the only " +
            "match in an Xpath3 session.")]
        public void FindElementsParentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext(sessionEngine: XpathEngines.Xpath3);

            // Act: resolve all matches of the parent of the cached child.
            var elements = repository.FindElements(
                session.SessionId,
                child.Id,
                NewLocator("..")
            ).ToArray();

            // Assert: exactly the desktop that owns the child is returned.
            Assert.HasCount(expected: 1, collection: elements);
            Assert.IsTrue(IsDesktop(elements[0]));
        }

        #region *** Data Set ***
        [DataRow(null, XpathEngines.Legacy, false)]
        [DataRow(null, XpathEngines.Xpath3, true)]
        [DataRow(XpathEngines.Legacy, XpathEngines.Xpath3, false)]
        [DataRow(XpathEngines.Xpath3, XpathEngines.Legacy, true)]
        #endregion
        [TestMethod(DisplayName = "Verify that the engine of the session wins over the server default, and that " +
            "the server default applies to a session that names no engine.")]
        public void ResolveElementEngineSelectionTest(
            string sessionEngine,
            string serverEngine,
            bool isXpath3
        )
        {
            // Arrange: a session and a server default that name the engines under test.
            var (repository, session, _) = NewContext(sessionEngine, serverEngine);

            // Act: resolve a locator the Xpath3 engine rejects with a cause. The original engine never reports a
            // cause: it ignores the unclosed predicate and searches for the control type alone.
            var (_, _, reason) = repository.ResolveElement(
                session: session.SessionId,
                element: string.Empty,
                locationStrategy: NewLocator(InvalidLocator)
            );

            // Assert: a cause is present exactly when the lookup ran on the Xpath3 engine.
            Assert.AreEqual(expected: isXpath3, actual: !string.IsNullOrEmpty(reason));
        }

        // Caches an element in the session the way a successful lookup does, so later lookups can start from it.
        private static UiaElementModel CacheElement(
            UiaSessionResponseModel session,
            IUIAutomationElement element
        )
        {
            // Convert the element to a model with a fresh id and publish it to the session-owned cache.
            var model = element.ConvertToElement();
            session.Elements[model.Id] = model;

            return model;
        }

        // Reads the name of the first top-level window that a locator predicate can carry without escaping.
        // Returns null when the desktop has no such window, which the calling test reports as a failed precondition.
        private static string GetWindowName()
        {
            // Search the desktop children for windows, because the locators under test name a Window step.
            var automation = new CUIAutomation8();
            var condition = automation.CreatePropertyCondition(
                UIA_PropertyIds.UIA_ControlTypePropertyId,
                UIA_ControlTypeIds.UIA_WindowControlTypeId
            );
            var desktop = automation.GetRootElement();
            var windows = desktop.FindAll(TreeScope.TreeScope_Children, condition);

            // Keep the first name that needs no escaping inside a quoted predicate value.
            for (var index = 0; index < windows.Length; index++)
            {
                var name = windows.GetElement(index).CurrentName;
                var isUsable = !string.IsNullOrWhiteSpace(name) && name.All(IsPredicateSafe);
                if (isUsable)
                {
                    return name;
                }
            }

            return null;
        }

        // Tests whether a model holds the desktop, the root element that owns every top-level window.
        private static bool IsDesktop(UiaElementModel model)
        {
            // Compare runtime identity instead of names, because the desktop name is localized.
            var automation = new CUIAutomation8();
            var desktop = automation.GetRootElement();

            return automation.CompareElements(model.UIAutomationElement, desktop) == 1;
        }

        // Tests whether a character is safe inside a quoted locator predicate value.
        private static bool IsPredicateSafe(char value)
        {
            // Reject the characters the locator parsers use as structure inside a predicate.
            return value != '\'' && value != '/' && value != '[' && value != ']' && !char.IsControl(value);
        }

        // Creates a repository over one session on the given engine, with the original engine as server default.
        private static (
            ElementsRepository Repository,
            UiaSessionResponseModel Session,
            UiaElementModel Child
        ) NewContext(string sessionEngine)
        {
            return NewContext(sessionEngine, serverEngine: XpathEngines.Legacy);
        }

        // Creates a repository over one session whose first desktop child is cached as the context element.
        // The session names its own engine, or none when the value is null, and the repository carries the server default.
        private static (
            ElementsRepository Repository,
            UiaSessionResponseModel Session,
            UiaElementModel Child
        ) NewContext(string sessionEngine, string serverEngine)
        {
            // Build the session the way the driver stores it, rooted at the desktop, with its engine option.
            var options = new UiaOptionsModel
            {
                XpathEngine = sessionEngine
            };
            var session = new UiaSessionResponseModel
            {
                Options = options
            };
            var sessions = new Dictionary<string, UiaSessionResponseModel>
            {
                [session.SessionId] = session
            };

            // Cache the first desktop child so lookups can start from an element that has a parent.
            var automation = new CUIAutomation8();
            var first = automation
                .GetRootElement()
                .FindFirst(TreeScope.TreeScope_Children, automation.CreateTrueCondition());
            var child = CacheElement(session, first);

            // Hand the server default to the repository the way dependency injection does.
            var settings = new XpathSettingsModel
            {
                Engine = serverEngine
            };
            var repository = new ElementsRepository(sessions, settings, logger: null);

            return (repository, session, child);
        }

        // Creates a locator strategy that carries one XPath value.
        private static LocationStrategyModel NewLocator(string value)
        {
            // Wrap the value the way the HTTP layer hands it to the repository.
            return new LocationStrategyModel
            {
                Value = value
            };
        }
    }
}
