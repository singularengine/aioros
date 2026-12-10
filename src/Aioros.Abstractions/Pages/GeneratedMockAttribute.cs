namespace Aioros.Pages;

/// <summary>Marks a mock the generator wrote for a view contract in a design build; it is never counted as the contract's implementation.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GeneratedMockAttribute : Attribute;
