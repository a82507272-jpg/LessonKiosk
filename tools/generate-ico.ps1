Add-Type -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class IcoBuilder
{
    public static void CreateIco(string pngPath, string icoPath)
    {
        using (Bitmap original = new Bitmap(pngPath))
        {
            int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };
            byte[][] dibStreams = new byte[sizes.Length][];

            for (int i = 0; i < sizes.Length; i++)
            {
                int size = sizes[i];
                using (Bitmap resized = new Bitmap(size, size, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(resized))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(original, 0, 0, size, size);
                    }

                    dibStreams[i] = BitmapToDib(resized);
                }
            }

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    // Header: ICONDIR
                    bw.Write((ushort)0); // Reserved
                    bw.Write((ushort)1); // Type 1 = ICO
                    bw.Write((ushort)sizes.Length); // Image count

                    int offset = 6 + (sizes.Length * 16);

                    // Write entries
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        int size = sizes[i];
                        byte[] dib = dibStreams[i];

                        bw.Write((byte)(size == 256 ? 0 : size)); // Width
                        bw.Write((byte)(size == 256 ? 0 : size)); // Height
                        bw.Write((byte)0); // Color count
                        bw.Write((byte)0); // Reserved
                        bw.Write((ushort)1); // Color planes
                        bw.Write((ushort)32); // Bit count (32bpp)
                        bw.Write((uint)dib.Length); // Image size in bytes
                        bw.Write((uint)offset); // Offset in file

                        offset += dib.Length;
                    }

                    // Write image data
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        bw.Write(dibStreams[i]);
                    }
                }

                File.WriteAllBytes(icoPath, ms.ToArray());
            }
        }
    }

    private static byte[] BitmapToDib(Bitmap bmp)
    {
        int width = bmp.Width;
        int height = bmp.Height;

        using (MemoryStream ms = new MemoryStream())
        {
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                // BITMAPINFOHEADER (40 bytes)
                bw.Write((uint)40); // biSize
                bw.Write((int)width); // biWidth
                bw.Write((int)(height * 2)); // biHeight (double height for XOR + AND)
                bw.Write((ushort)1); // biPlanes
                bw.Write((ushort)32); // biBitCount
                bw.Write((uint)0); // biCompression = BI_RGB
                bw.Write((uint)(width * height * 4)); // biSizeImage (XOR only)
                bw.Write((int)0); // biXPelsPerMeter
                bw.Write((int)0); // biYPelsPerMeter
                bw.Write((uint)0); // biClrUsed
                bw.Write((uint)0); // biClrImportant

                // Write XOR mask (bottom-up BGRA)
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    byte[] row = new byte[width * 4];
                    for (int y = height - 1; y >= 0; y--)
                    {
                        IntPtr srcRow = new IntPtr(bd.Scan0.ToInt64() + (y * bd.Stride));
                        System.Runtime.InteropServices.Marshal.Copy(srcRow, row, 0, row.Length);
                        bw.Write(row);
                    }
                }
                finally
                {
                    bmp.UnlockBits(bd);
                }

                // Write AND mask (1 bit per pixel, padded to 32-bit boundary, bottom-up)
                int andStride = ((width + 31) / 32) * 4;
                byte[] andRow = new byte[andStride]; // All 0s because alpha channel in 32bpp handles transparency
                for (int y = 0; y < height; y++)
                {
                    bw.Write(andRow);
                }
            }

            return ms.ToArray();
        }
    }
}
"@ -ReferencedAssemblies "System.Drawing"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Resolve-Path (Join-Path $scriptDir "..")
$pngPath = Join-Path $rootDir "ui\shared\assets\app-icon.png"

$targetIcoPaths = @(
    (Join-Path $rootDir "app.ico"),
    (Join-Path $rootDir "ui\shared\assets\app.ico"),
    (Join-Path $rootDir "src\LessonKiosk.App\app.ico"),
    (Join-Path $rootDir "src\LessonKiosk.Presentation\app.ico"),
    (Join-Path $rootDir "src\LessonKiosk.Watchdog\app.ico")
)

$tempIco = [System.IO.Path]::GetTempFileName() + ".ico"
try {
    [IcoBuilder]::CreateIco($pngPath, $tempIco)
    foreach ($target in $targetIcoPaths) {
        $parent = Split-Path -Parent $target
        if (Test-Path $parent) {
            Copy-Item $tempIco $target -Force
            Write-Host "Updated: $target"
        }
    }
} finally {
    if (Test-Path $tempIco) { Remove-Item $tempIco -Force }
}
Write-Host "Icon generation completed successfully."
