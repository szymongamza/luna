namespace Luna.Desktop.Theme;

// Null selects the platform theme, including subsequent OS changes.
public sealed class DefaultThemeAdapter : IThemeAdapter
{
    public void Start(Action<Palette?> apply) => apply(null);
    public void Dispose() { }
}
