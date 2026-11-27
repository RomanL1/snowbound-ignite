using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Shared UI typeface (D7.15): the generated Snowbound Display face, loaded once from Resources. Falls back to
    /// Unity's built-in legacy font if the asset is missing, so the HUD still builds on an incomplete checkout.
    /// </summary>
    public static class GameFont
    {
        const string ResourcePath = "Fonts/SnowboundDisplay";
        static Font _display;

        public static Font Display
        {
            get
            {
                if (_display == null)
                {
                    _display = Resources.Load<Font>(ResourcePath);
                    if (_display == null) _display = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return _display;
            }
        }
    }
}
