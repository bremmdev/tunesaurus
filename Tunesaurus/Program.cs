using Microsoft.UI.Reactor;
using Tunesaurus;

ReactorApp.Run<TunerApp>(new WindowSpec
{
    Title = "Tunesaurus",
    Width = 720,
    Height = 405,
    ResizeMode = WindowResizeMode.CanMinimize,
    IsMaximizable = false,
    StartPosition = WindowStartPosition.CenterOnPrimary,
    Icon = WindowIcon.FromPath(Path.Combine(AppContext.BaseDirectory, "Assets", "tunesaurus.ico")),
});
