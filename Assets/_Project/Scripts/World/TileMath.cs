using System;

namespace FitBeasts.World
{
    /// <summary>Web Mercator (slippy map) maths for OpenStreetMap tiles.</summary>
    public static class TileMath
    {
        public const int Zoom = 17; public const double R = 6378137.0;
        public static double MercX(double lon) => lon * Math.PI / 180.0 * R;
        public static double MercY(double lat) => Math.Log(Math.Tan(Math.PI / 4.0 + lat * Math.PI / 360.0)) * R;
        public static double TileSize(int z) => 2.0 * Math.PI * R / (1 << z);
        public static (int x, int y) TileAt(double lat, double lon, int z)
        {
            double n = 1 << z, lr = lat * Math.PI / 180.0;
            return ((int)Math.Floor((lon + 180.0) / 360.0 * n), (int)Math.Floor((1.0 - Math.Log(Math.Tan(lr) + 1.0 / Math.Cos(lr)) / Math.PI) / 2.0 * n));
        }
        /// <summary>North-west corner of a tile, in Mercator metres.</summary>
        public static (double mx, double my) TileCorner(int x, int y, int z) { double s = TileSize(z); return (x * s - Math.PI * R, Math.PI * R - y * s); }
    }
}
