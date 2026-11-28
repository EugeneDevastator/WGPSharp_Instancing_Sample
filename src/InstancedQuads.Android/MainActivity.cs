using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace InstancedQuads.Android;

[Activity(
    Label = "WebGPU Quads",
    MainLauncher = true,
    Theme = "@android:style/Theme.Material.NoActionBar.Fullscreen",
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public sealed class MainActivity : Activity
{
    private QuadSurfaceView _view = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        GpuBootstrapper.RegisterDllResolver();
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        _view = new QuadSurfaceView(this);

        var root = new FrameLayout(this);
        root.AddView(
            _view,
            new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent));

        var buttons = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var addButton = new Button(this) { Text = "+1000" };
        var removeButton = new Button(this) { Text = "-1000" };
        addButton.Click += (_, _) => _view.RequestAdd(1000);
        removeButton.Click += (_, _) => _view.RequestRemove(1000);
        buttons.AddView(addButton);
        buttons.AddView(removeButton);

        root.AddView(
            buttons,
            new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.WrapContent,
                ViewGroup.LayoutParams.WrapContent)
            {
                Gravity = GravityFlags.Bottom | GravityFlags.CenterHorizontal,
                BottomMargin = 64,
            });

        SetContentView(root);
    }

    protected override void OnDestroy()
    {
        _view.Stop();
        base.OnDestroy();
    }
}
