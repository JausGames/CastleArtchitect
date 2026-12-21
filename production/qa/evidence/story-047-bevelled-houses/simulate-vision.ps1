# Port of simulate-vision.py for machines without numpy/Pillow: the same deterministic QA views of a retained native
# screenshot (grey, protan, deutan, tritan), written beside it as <name>-<kind>.png. Same matrices (Machado et al. 2009,
# full severity, https://doi.org/10.1109/TVCG.2009.113), applied in linear sRGB, same encode and round-half-even.
# Simulated review views, not an in-game accessibility mode.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File simulate-vision.ps1 <screenshot.png> [-Compare]
#
# -Compare writes nothing: it reports, per view, how many pixels differ from the existing <name>-<kind>.png files.

$source = (Resolve-Path -LiteralPath $args[0]).ProviderPath
$compare = $args -contains '-Compare'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class VisionSim
{
    static readonly double[][,] M = {
        null,
        new double[,]{{0.152286,1.052583,-0.204868},{0.114503,0.786281,0.099216},{-0.003882,-0.048116,1.051998}},
        new double[,]{{0.367322,0.860646,-0.227968},{0.280085,0.672501,0.047413},{-0.011820,0.042940,0.968881}},
        new double[,]{{1.255528,-0.076749,-0.178779},{-0.078411,0.930809,0.147602},{0.004733,0.691367,0.303900}},
    };
    public static readonly string[] Kinds = { "grey", "protan", "deutan", "tritan" };

    static double Decode(int v) { double s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
    static byte Encode(double l)
    {
        l = Math.Min(1, Math.Max(0, l));
        double s = l <= 0.0031308 ? l * 12.92 : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055;
        return (byte)Math.Round(s * 255, MidpointRounding.ToEven);
    }

    static byte[] Read(string path, out int w, out int h)
    {
        using (var image = new Bitmap(path))
        using (var bmp = image.Clone(new Rectangle(0, 0, image.Width, image.Height), PixelFormat.Format24bppRgb))
        {
            w = bmp.Width; h = bmp.Height;
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            var bytes = new byte[data.Stride * h]; Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            int stride = data.Stride; bmp.UnlockBits(data);
            var rgb = new byte[w * h * 3];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 3, o = (y * w + x) * 3;
                rgb[o] = bytes[i + 2]; rgb[o + 1] = bytes[i + 1]; rgb[o + 2] = bytes[i]; // BGR -> RGB
            }
            return rgb;
        }
    }

    public static byte[] View(string path, int kind, out int w, out int h)
    {
        var rgb = Read(path, out w, out h);
        var lut = new double[256]; for (int v = 0; v < 256; v++) lut[v] = Decode(v);
        var output = new byte[rgb.Length];
        for (int p = 0; p < rgb.Length; p += 3)
        {
            double r = lut[rgb[p]], g = lut[rgb[p + 1]], b = lut[rgb[p + 2]];
            if (kind == 0)
            {
                byte e = Encode(r * 0.2126 + g * 0.7152 + b * 0.0722);
                output[p] = output[p + 1] = output[p + 2] = e;
            }
            else
            {
                var m = M[kind];
                for (int c = 0; c < 3; c++) output[p + c] = Encode(m[c, 0] * r + m[c, 1] * g + m[c, 2] * b);
            }
        }
        return output;
    }

    public static void Save(byte[] rgb, int w, int h, string path)
    {
        using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
        {
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            var bytes = new byte[data.Stride * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * data.Stride + x * 3, o = (y * w + x) * 3;
                bytes[i] = rgb[o + 2]; bytes[i + 1] = rgb[o + 1]; bytes[i + 2] = rgb[o];
            }
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length); bmp.UnlockBits(data);
            bmp.Save(path, ImageFormat.Png);
        }
    }

    public static string Compare(byte[] rgb, string existing)
    {
        int w, h; var other = Read(existing, out w, out h);
        if (other.Length != rgb.Length) return "size differs";
        int pixels = 0, worst = 0;
        for (int p = 0; p < rgb.Length; p += 3)
        {
            int d = Math.Max(Math.Abs(rgb[p] - other[p]), Math.Max(Math.Abs(rgb[p + 1] - other[p + 1]), Math.Abs(rgb[p + 2] - other[p + 2])));
            if (d > 0) pixels++; if (d > worst) worst = d;
        }
        return pixels + " of " + (rgb.Length / 3) + " pixels differ, largest channel difference " + worst;
    }
}
'@
$folder = [IO.Path]::GetDirectoryName($source); $stem = [IO.Path]::GetFileNameWithoutExtension($source)
for ($k = 0; $k -lt 4; $k++) {
    $w = 0; $h = 0
    $view = [VisionSim]::View($source, $k, [ref]$w, [ref]$h)
    $target = Join-Path $folder "$stem-$([VisionSim]::Kinds[$k]).png"
    if ($compare) { "$([VisionSim]::Kinds[$k]): " + [VisionSim]::Compare($view, $target) }
    else { [VisionSim]::Save($view, $w, $h, $target); [IO.Path]::GetFileName($target) }
}
"source sha256 " + (Get-FileHash -Algorithm SHA256 -LiteralPath $source).Hash.ToLowerInvariant()
