namespace Luna.Desktop.Theme;

public interface IThemeAdapter : IDisposable
{
    void Start(Action<Palette?> apply);
}
