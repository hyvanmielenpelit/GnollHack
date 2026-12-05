using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using SkiaSharp;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* Fonts: the custom typefaces, loaded from embedded assets, and the start-up font warm-up */
    public static partial class GHApp
    {
        // WORKAROUND(WA-MAUI-0022): First use of a custom font sometimes fails on Windows
        /* Force lazy loading for MAUI fonts, which seems to sometimes fail on Windows */
        public static async Task InitBaseFontsViaGrid(Grid grid)
        {
            string[] fonts = new string[]
            {
                "Diablo",
                "Immortal",
                "Underwood",
                "LatoRegular",
                "DejaVuSansMono",
                "DejaVuSansMonoBold"
            };

            foreach (var font in fonts)
            {
                var lbl = new Label
                {
                    Text = "G",
                    FontFamily = font,
                    Opacity = 0
                };

#if GNH_MAUI
                TaskCompletionSource tcs = new TaskCompletionSource();
                lbl.HandlerChanged += (s, e) =>
                {
                    Debug.WriteLine("Handler changed " + (lbl.Handler is not null ? "on" : "off") + " for " + font);
                    if (lbl.Handler is not null)
                        tcs.TrySetResult();
                };
#endif
                grid.Children.Add(lbl);

                await Task.Yield();
#if GNH_MAUI
                await tcs.Task.WaitAsync(TimeSpan.FromMilliseconds(84));
#else
                await Task.Delay(42);
#endif
                await Task.Yield();

                grid.Children.Remove(lbl);

                await Task.Yield();
            }
        }

        public static SKTypeface DiabloTypeface;
        public static SKTypeface ImmortalTypeface;
        public static SKTypeface EndorTypeface;
        public static SKTypeface XizorTypeface;
        public static SKTypeface UnderwoodTypeface;
        public static SKTypeface DejaVuSansMonoTypeface;
        public static SKTypeface DejaVuSansMonoBoldTypeface;
        public static SKTypeface LatoRegular;
        public static SKTypeface LatoBold;
        public static SKTypeface ARChristyTypeface;

        private static Dictionary<string, SKTypeface> TypefaceDictionary = new Dictionary<string, SKTypeface>();
        public static SKTypeface GetTypefaceByName(string fontname)
        {
            SKTypeface res = null;
            if (TypefaceDictionary.TryGetValue(fontname, out res))
            {
                if (res != null)
                    return res;
                else
                    return LatoRegular;
            }
            else
                return LatoRegular;
        }

        private static SKTypeface LoadEmbeddedAssetTypeface(string typefaceAlias, string typefaceFileName)
        {
            string resourcePath = AppResourceName + ".Assets." + typefaceFileName;
            SKTypeface res = null;
            try
            {
                using (Stream stream = _assembly.GetManifestResourceStream(resourcePath))
                {
                    res = SKTypeface.FromStream(stream);
                    TypefaceDictionary.Add(typefaceAlias, res);
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("LoadEmbeddedAssetTypeface (" + resourcePath + "): " + ex.Message);
            }
            return res;
        }

        public static void InitBaseTypefaces()
        {
            DiabloTypeface = LoadEmbeddedAssetTypeface("Diablo", "diablo_h.ttf");
            UnderwoodTypeface = LoadEmbeddedAssetTypeface("Underwood", "uwch.ttf");
            ImmortalTypeface = LoadEmbeddedAssetTypeface("Immortal", "Immortal-Regular.ttf");
            ARChristyTypeface = LoadEmbeddedAssetTypeface("ARChristy", "archristy.ttf");
        }

        public static void InitAdditionalTypefaces()
        {
            EndorTypeface = LoadEmbeddedAssetTypeface("Endor", "endr.ttf");
            XizorTypeface = LoadEmbeddedAssetTypeface("Xizor", "shxi.ttf");
            DejaVuSansMonoTypeface = LoadEmbeddedAssetTypeface("DejaVuSansMono", "DejaVuSansMono.ttf");
            DejaVuSansMonoBoldTypeface = LoadEmbeddedAssetTypeface("DejaVuSansMonoBold", "DejaVuSansMono-Bold.ttf");
            LatoRegular = LoadEmbeddedAssetTypeface("LatoRegular", "Lato-Regular.ttf");
            LatoBold = LoadEmbeddedAssetTypeface("LatoBold", "Lato-Bold.ttf");
        }
    }
}
