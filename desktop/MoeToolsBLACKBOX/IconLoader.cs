using System.Windows;
using System.Windows.Media.Imaging;

namespace MoeToolsBLACKBOX;

/// <summary>加载 Assets 下内嵌的 .ico 图标，并挑选最大分辨率帧以便卡片高清显示。</summary>
public static class IconLoader
{
    public static BitmapSource Load(string fileName)
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/" + fileName, UriKind.Absolute);
            var dec = BitmapDecoder.Create(uri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapFrame best = null;
            foreach (var f in dec.Frames)
            {
                if (best == null || f.PixelWidth > best.PixelWidth) best = f;
            }
            if (best == null) return null;
            best.Freeze();
            return best;
        }
        catch (Exception ex)
        {
            Diag.Log("icon load failed " + fileName + ": " + ex.Message);
            return null;
        }
    }
}
