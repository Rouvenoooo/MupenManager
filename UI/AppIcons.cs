using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;

namespace MupenManager.UI;

/// <summary>Images embedded in the executable: the MupenManager logo and the Mupen64 logo.</summary>
public static class AppIcons
{
    private const string MupenResource = "MupenManager.Assets.mupen64.png";
    private const string ManagerResource = "MupenManager.Assets.mupenmanager_logo.png";
    private static Bitmap? _mupen;
    private static Bitmap? _manager;

    public static Bitmap MupenLogo(int size) => Scale(Load(ref _mupen, MupenResource), size);

    public static Bitmap ManagerLogo(int size) => Scale(Load(ref _manager, ManagerResource), size);

    private static Bitmap Scale(Bitmap source, int size)
    {
        var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(result);
        g.Clear(Color.Transparent);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(source, new Rectangle(0, 0, size, size));
        return result;
    }

    private static Bitmap Load(ref Bitmap? cache, string resource)
    {
        if (cache is not null) return cache;
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource);
        if (stream is null)
        {
            cache = new Bitmap(8, 8);
            return cache;
        }
        using var source = new Bitmap(stream);
        cache = new Bitmap(source);
        return cache;
    }
}
