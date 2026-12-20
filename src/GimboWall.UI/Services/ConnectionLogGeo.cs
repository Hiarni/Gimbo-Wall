using GimboWall.Common.Geo;
using GimboWall.Service.Engine;

namespace GimboWall.UI.Services;

/// <summary>Resolves the country of the connection log entries once, as every view shares them.</summary>
public static class ConnectionLogGeo
{
    /// <summary>Resolves entries without a country; force looks them all up again, e.g. after the geo database was downloaded.</summary>
    public static void Resolve(IReadOnlyList<ConnectionLogEntry> entries, bool force = false)
    {
        bool isGeoReady = GeoCountry.IsReady;
        foreach (var entry in entries)
        {
            if (entry.GeoResolved && !force) continue;
            if (string.IsNullOrEmpty(entry.RemoteAddress))
            {
                entry.Geo = GeoResult.Unknown;
                entry.GeoResolved = true;
                continue;
            }
            var res = GeoCountry.Lookup(entry.RemoteAddress);
            entry.Geo = res;
            if (isGeoReady || res.Kind != GeoKind.Unknown)
            {
                entry.GeoResolved = true;
            }
        }
    }
}
