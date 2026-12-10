namespace Aioros.Pages;

/// <summary>
/// Marks an interface as a view contract: a page whose <c>x:DataType</c> names it binds to the contract, and its model is the
/// app's one hand-written class implementing it. In design builds the generator also writes a mock of the contract, filled
/// from the page's <c>Page.scenarios.json</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Interface, Inherited = false)]
public sealed class ViewContractAttribute : Attribute;
