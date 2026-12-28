using SkiaSharp;

namespace ECommerceAI.Services.Implementations
{
    /// <summary>Resize + nén ảnh blog về JPEG, xoay đúng chiều theo EXIF (ảnh chụp từ điện thoại hay bị nằm ngang)</summary>
    public static class BlogImageProcessor
    {
        public const int MaxDimension = 1080;
        public const int Quality = 78;

        /// <summary>Trả null nếu dữ liệu không phải ảnh giải mã được</summary>
        public static byte[]? Process(Stream input)
        {
            try
            {
                using var data = SKData.Create(input);
                using var codec = SKCodec.Create(data);
                if (codec == null) return null;

                using var bitmap = SKBitmap.Decode(codec);
                if (bitmap == null) return null;

                using var oriented = ApplyOrigin(bitmap, codec.EncodedOrigin);
                var scale = Math.Min(1.0, (double)MaxDimension / Math.Max(oriented.Width, oriented.Height));
                var w = Math.Max(1, (int)Math.Round(oriented.Width * scale));
                var h = Math.Max(1, (int)Math.Round(oriented.Height * scale));

                using var resized = scale < 1.0 ? oriented.Resize(new SKImageInfo(w, h), SKFilterQuality.Medium) : oriented.Copy();
                if (resized == null) return null;

                // Ảnh PNG trong suốt lưu JPEG sẽ ra nền đen, nên đổ nền trắng trước
                using var surface = SKSurface.Create(new SKImageInfo(resized.Width, resized.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
                surface.Canvas.Clear(SKColors.White);
                surface.Canvas.DrawBitmap(resized, 0, 0);
                using var image = surface.Snapshot();
                using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, Quality);
                return encoded?.ToArray();
            }
            catch
            {
                return null;
            }
        }

        private static SKBitmap ApplyOrigin(SKBitmap src, SKEncodedOrigin origin)
        {
            // Chỉ xử lý 3 hướng xoay phổ biến của ảnh điện thoại; các hướng lật gương hiếm gặp thì giữ nguyên
            int angle = origin switch
            {
                SKEncodedOrigin.RightTop => 90,
                SKEncodedOrigin.BottomRight => 180,
                SKEncodedOrigin.LeftBottom => 270,
                _ => 0,
            };
            if (angle == 0) return src.Copy();

            var swap = angle != 180;
            var rotated = new SKBitmap(swap ? src.Height : src.Width, swap ? src.Width : src.Height);
            using var canvas = new SKCanvas(rotated);
            canvas.Translate(rotated.Width / 2f, rotated.Height / 2f);
            canvas.RotateDegrees(angle);
            canvas.Translate(-src.Width / 2f, -src.Height / 2f);
            canvas.DrawBitmap(src, 0, 0);
            return rotated;
        }
    }
}
