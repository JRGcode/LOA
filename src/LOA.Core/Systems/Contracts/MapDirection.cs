using System;
using LOA.Services.Spawning;

namespace LOA.Systems.Contracts
{
    /// <summary>The eight compass points, for scout reports.</summary>
    public enum MapDirection
    {
        North,
        NorthEast,
        East,
        SouthEast,
        South,
        SouthWest,
        West,
        NorthWest,
    }

    /// <summary>
    /// Works out which way a point lies from a settlement. On the campaign map +Y is north and +X is east
    /// (checked against SandBox settlements.xml: Sturgian towns have the highest Y, Aserai the lowest,
    /// Vlandian the lowest X and Khuzait the highest).
    /// </summary>
    public static class MapDirections
    {
        /// <summary>Closer than this, a report just says "near".</summary>
        public const float NearDistance = 3f;

        /// <summary>The compass point from <paramref name="from"/> to <paramref name="to"/>, or null when they are close.</summary>
        public static MapDirection? From(MapPoint from, MapPoint to)
        {
            if (from.DistanceTo(to) < NearDistance)
            {
                return null;
            }

            // Degrees clockwise from north.
            var bearing = Math.Atan2(to.X - from.X, to.Y - from.Y) * 180.0 / Math.PI;
            if (bearing < 0)
            {
                bearing += 360.0;
            }

            return (MapDirection)((int)Math.Round(bearing / 45.0) % 8);
        }
    }
}
