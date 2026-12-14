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
    public sealed class ElementsRepositoryRelativeLocatorTests
    {
        [TestMethod(DisplayName = "Verify that a lone current-element step returns the cached element with its own id.")]
        public void FindElementCurrentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext();

            // Act: resolve the current element below the cached child.
            var locator = NewLocator(".");
            var (status, element) = repository.FindElement(session.SessionId, child.Id, locator);

            // Assert: the request succeeds and returns the cached element, not a new copy.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.AreEqual(expected: child.Id, actual: element.Id);
        }

        [TestMethod(DisplayName = "Verify that a current-element step without a cached element is a bad request.")]
        public void FindElementCurrentStepWithoutContextTest()
        {
            // Arrange: a session with no cached element, so the step has no element to keep.
            var (repository, session, _) = NewContext();

            // Act: resolve the current element at session level.
            var (status, element) = repository.FindElement(session.SessionId, NewLocator("."));

            // Assert: the request is rejected and no element is returned.
            Assert.AreEqual(expected: StatusCodes.Status400BadRequest, actual: status);
            Assert.IsNull(element);
        }

        [TestMethod(DisplayName = "Verify that a current-element step before a parent step resolves the parent.")]
        public void FindElementCurrentThenParentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext();

            // Act: keep the child, then move to its parent.
            var locator = NewLocator("./..");
            var (status, element) = repository.FindElement(session.SessionId, child.Id, locator);

            // Assert: the request succeeds and the result is the desktop that owns the child.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.IsTrue(IsDesktop(element));
        }

        [TestMethod(DisplayName = "Verify that a current-element step before a selector resolves below the " +
            "cached element.")]
        public void FindElementCurrentThenSelectorTest()
        {
            // Arrange: cache the desktop as context and pick a named top-level window to search for.
            var (repository, session, _) = NewContext();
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

        [TestMethod(DisplayName = "Verify that a parent step returns the parent of the cached element.")]
        public void FindElementParentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext();

            // Act: move to the parent of the cached child.
            var locator = NewLocator("..");
            var (status, element) = repository.FindElement(session.SessionId, child.Id, locator);

            // Assert: the request succeeds and the result is the desktop that owns the child.
            Assert.AreEqual(expected: StatusCodes.Status200OK, actual: status);
            Assert.IsTrue(IsDesktop(element));
        }

        [TestMethod(DisplayName = "Verify that a parent step above the tree root is reported as not found.")]
        public void FindElementParentStepAboveRootTest()
        {
            // Arrange: cache the desktop, which is the root of the tree and has no parent.
            var (repository, session, _) = NewContext();
            var desktop = CacheElement(session, new CUIAutomation8().GetRootElement());

            // Act: move to the parent of the tree root.
            var locator = NewLocator("..");
            var (status, element) = repository.FindElement(session.SessionId, desktop.Id, locator);

            // Assert: the request is reported as not found and no element is returned.
            Assert.AreEqual(expected: StatusCodes.Status404NotFound, actual: status);
            Assert.IsNull(element);
        }

        [TestMethod(DisplayName = "Verify that a lone current-element step returns the cached element as the only " +
            "match.")]
        public void FindElementsCurrentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext();

            // Act: resolve all matches of the current element below the cached child.
            var locator = NewLocator(".");
            var elements = repository.FindElements(session.SessionId, child.Id, locator).ToArray();

            // Assert: exactly the cached element is returned, with its own id.
            Assert.HasCount(expected: 1, collection: elements);
            Assert.AreEqual(expected: child.Id, actual: elements[0].Id);
        }

        [TestMethod(DisplayName = "Verify that a current-element step without a cached element returns no matches.")]
        public void FindElementsCurrentStepWithoutContextTest()
        {
            // Arrange: a session with no cached element, so the step has no element to keep.
            var (repository, session, _) = NewContext();

            // Act: resolve all matches of the current element at session level.
            var elements = repository.FindElements(session.SessionId, NewLocator("."));

            // Assert: nothing is returned.
            Assert.IsEmpty(elements);
        }

        [TestMethod(DisplayName = "Verify that a parent step returns the parent of the cached element as the only " +
            "match.")]
        public void FindElementsParentStepTest()
        {
            // Arrange: cache the first desktop child as the context element of the lookup.
            var (repository, session, child) = NewContext();

            // Act: resolve all matches of the parent of the cached child.
            var locator = NewLocator("..");
            var elements = repository.FindElements(session.SessionId, child.Id, locator).ToArray();

            // Assert: exactly the desktop that owns the child is returned.
            Assert.HasCount(expected: 1, collection: elements);
            Assert.IsTrue(IsDesktop(elements[0]));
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
            // Search the desktop children for windows, because the locator under test names a Window step.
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
            // Reject the characters the locator parser uses as structure inside a predicate.
            return value != '\'' && value != '/' && value != '[' && value != ']' && !char.IsControl(value);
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

        // Creates a repository over one session whose first desktop child is cached as the context element.
        private static (
            ElementsRepository Repository,
            UiaSessionResponseModel Session,
            UiaElementModel Child
        ) NewContext()
        {
            // Build the session the way the driver stores it, rooted at the desktop.
            var session = new UiaSessionResponseModel();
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

            return (new ElementsRepository(sessions), session, child);
        }
    }
}
