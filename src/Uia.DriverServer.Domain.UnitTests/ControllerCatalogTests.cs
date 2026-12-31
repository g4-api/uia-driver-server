using Microsoft.VisualStudio.TestTools.UnitTesting;

using Swashbuckle.AspNetCore.Annotations;

using System;
using System.Linq;
using System.Net;
using System.Reflection;

using Uia.DriverServer.Controllers;

namespace Uia.DriverServer.Domain.UnitTests;

[TestClass]
[TestCategory("ControllerCatalog")]
[TestCategory("UnitTest")]
public sealed class ControllerCatalogTests
{
    [TestMethod(DisplayName = "Verify that every text of a controller catalog is published by its own action.")]
    #region *** Data Set ***
    [DataRow(typeof(ActionsController))]
    [DataRow(typeof(User32Controller))]
    #endregion
    public void CatalogEntriesTest(Type controller)
    {
        // Arrange: the catalog is private, because its text belongs to the controller alone.
        var entries = controller
            .GetNestedType(name: "Catalog", BindingFlags.NonPublic)
            .GetNestedTypes(BindingFlags.Public);

        // Act: compare every constant with the attribute that has to publish it.
        var problems = entries.SelectMany(i => FindProblems(controller, entry: i)).ToArray();

        // Assert: a constant that no attribute reads, or that another action reads, is listed by name.
        Assert.IsNotEmpty(entries);
        Assert.IsEmpty(problems, message: string.Join(", ", problems));
    }

    // Lists the constants of one catalog entry whose text the action does not publish.
    private static string[] FindProblems(Type controller, Type entry)
    {
        // The entry carries the name of its action.
        var action = controller.GetMethod(entry.Name);

        if (action == null)
        {
            return [$"{entry.Name} names no action"];
        }

        // Pair each constant with the text that the matching attribute publishes.
        var operation = action.GetCustomAttribute<SwaggerOperationAttribute>();
        var texts = GetConstants(entry)
            .Select(i => (Constant: i, Text: GetOperationText(operation, name: i.Name)));
        var parameters = GetConstants(entry.GetNestedType("Parameters"))
            .Select(i => (Constant: i, Text: GetParameterText(action, name: i.Name)));
        var responses = GetConstants(entry.GetNestedType("Responses"))
            .Select(i => (Constant: i, Text: GetResponseText(action, name: i.Name)));

        return
        [
            .. texts
                .Concat(parameters)
                .Concat(responses)
                .Where(i => !Equals(i.Constant.GetRawConstantValue(), i.Text))
                .Select(i => $"{entry.Name}.{i.Constant.Name}")
        ];
    }

    // Gets the constants of a catalog class; an entry without the class has none.
    private static FieldInfo[] GetConstants(Type type)
    {
        return type?.GetFields(BindingFlags.Public | BindingFlags.Static) ?? [];
    }

    // Gets the published text of the action itself: its summary or its description.
    private static string GetOperationText(SwaggerOperationAttribute operation, string name)
    {
        return name == "Summary"
            ? operation.Summary
            : operation.Description;
    }

    // Gets the published text of the parameter with the name of the constant.
    private static string GetParameterText(MethodInfo action, string name)
    {
        // Ignore letter case, because a constant starts with a capital letter and a parameter does not.
        var parameter = action
            .GetParameters()
            .SingleOrDefault(i => i.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        return parameter?.GetCustomAttribute<SwaggerParameterAttribute>()?.Description
            ?? parameter?.GetCustomAttribute<SwaggerRequestBodyAttribute>()?.Description;
    }

    // Gets the published text of the response whose status has the name of the constant.
    private static string GetResponseText(MethodInfo action, string name)
    {
        // An unknown status name is an error of the catalog, so the conversion is allowed to fail the test.
        var statusCode = (int)Enum.Parse<HttpStatusCode>(name, ignoreCase: true);

        return action
            .GetCustomAttributes<SwaggerResponseAttribute>()
            .SingleOrDefault(i => i.StatusCode == statusCode)
            ?.Description;
    }
}
