using System.Runtime.InteropServices;

namespace unlockfps_nc.Utility
{
    // The designer draws the classic caption, but on Windows 10/11 the caption buttons are much wider (46px each at 96 DPI),
    // so a title that fits in the designer can be cut off at runtime. This widens the form until the title fits between
    // the icon and the caption buttons. Controls anchored to the right follow.
    internal static class CaptionFit
    {
        // Distance from the client area's left edge to the title text, besides the small icon itself (measured on Windows 10).
        private const int IconPadding = 14;
        // Space kept between the end of the title and the caption buttons, so it is not drawn with an ellipsis.
        private const int TextGap = 12;

        public static void Apply(Form form)
        {
            if (Native.DwmGetWindowAttribute(form.Handle, Native.DWMWA_CAPTION_BUTTON_BOUNDS, out var buttons, Marshal.SizeOf<RECT>()) != 0)
                return;

            var buttonsLeft = buttons.Left;
            if (buttonsLeft <= 0)
                return;

            var scale = form.DeviceDpi / 96f;
            var clientLeft = form.RectangleToScreen(form.ClientRectangle).Left - form.Left;
            var iconWidth = form.ShowIcon ? SystemInformation.SmallIconSize.Width + (int)Math.Ceiling(IconPadding * scale) : 0;
            var textWidth = TextRenderer.MeasureText(form.Text, SystemFonts.CaptionFont).Width;

            var needed = clientLeft + iconWidth + textWidth + (int)Math.Ceiling(TextGap * scale);
            if (needed > buttonsLeft)
                form.Width += needed - buttonsLeft;
        }
    }
}
