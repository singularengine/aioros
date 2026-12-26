namespace Aioros.Runtime.Rendering;

/// <summary>
/// What the controls of a post's fields do on their own while the plan binds and runs it, followed through the resolver
/// (<see cref="IFieldResolver.Follow"/>) from before the first field is bound until the post's command has run.
/// </summary>
internal sealed class FollowedFields : IDisposable
{
    private readonly List<IDisposable> _followed;

    private FollowedFields(List<IDisposable> followed) => _followed = followed;

    public static FollowedFields Of(FieldLog fields, IFieldResolver resolver)
    {
        var followed = new List<IDisposable>();
        foreach (var field in fields.Fields)
        {
            if (field.Field is { } spec && resolver.Follow(spec, field.Scope) is { } follow)
            {
                followed.Add(follow);
            }
        }

        return new FollowedFields(followed);
    }

    public void Dispose() => _followed.ForEach(static follow => follow.Dispose());
}
