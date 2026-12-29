namespace Bad.Target;

public sealed class Target
{
    public static bool Styled(dynamic control, object property) => control.IsSet(property);

    public static bool Local(dynamic control, object property) => control.GetDiagnostic(property).Priority == BindingPriority.LocalValue;

    public static void Hold(dynamic control, object property) => control.SetValue(property, null, BindingPriority.Animation);
}
