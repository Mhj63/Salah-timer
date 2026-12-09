using System;
using System.Device.Location;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SalahTimer.Core
{
    /// <summary>
    /// The only network features: the GitHub update check and (optional) location naming.
    /// Prayer times never need the internet.
    /// </summary>
    internal static class Online
    {
        private static readonly HttpClient Http;

        static Online()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            Http.DefaultRequestHeaders.Add("User-Agent", "SalahTimer/" + AppInfo.VersionText);
        }

        // --- Update check (GitHub Releases) ---------------------------------

        [DataContract]
        private sealed class Release
        {
            [DataMember(Name = "tag_name")] public string Tag { get; set; }
            [DataMember(Name = "html_url")] public string Url { get; set; }
            [DataMember(Name = "assets")] public Asset[] Assets { get; set; }
        }

        [DataContract]
        private sealed class Asset
        {
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "browser_download_url")] public string DownloadUrl { get; set; }
            [DataMember(Name = "digest")] public string Digest { get; set; }   // "sha256:<hex>"
        }

        /// <summary>A downloadable file from a release, with GitHub's SHA-256 checksum.</summary>
        public sealed class UpdateFile
        {
            public string Url;
            public string Sha256;
        }

        public sealed class UpdateInfo
        {
            public Version Version;
            public string Url;
            public UpdateFile Setup;     // SalahTimer-Setup-x.y.z.exe, for installed copies
            public UpdateFile Portable;  // SalahTimer.exe, for copies run without installing
        }

        private static UpdateFile FindFile(Release rel, Func<string, bool> match)
        {
            foreach (var a in rel.Assets ?? new Asset[0])
            {
                if (a?.Name == null || !match(a.Name)) continue;
                var d = a.Digest ?? "";
                if (!d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return null; // never install unchecked files
                return new UpdateFile { Url = a.DownloadUrl, Sha256 = d.Substring(7) };
            }
            return null;
        }

        /// <summary>Returns release info if a newer version exists, otherwise null.</summary>
        public static async Task<UpdateInfo> CheckForUpdateAsync()
        {
            if (!AppInfo.RepoConfigured) return null;

            var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{AppInfo.RepoSlug}/releases/latest");
            req.Headers.Add("Accept", "application/vnd.github+json");
            using (var resp = await Http.SendAsync(req).ConfigureAwait(false))
            {
                if (resp.StatusCode == HttpStatusCode.NotFound) return null; // no releases yet
                resp.EnsureSuccessStatusCode();
                var json = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                var rel = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(new MemoryStream(json));
                var tag = (rel?.Tag ?? "").TrimStart('v', 'V');
                if (!Version.TryParse(tag, out var v)) return null;
                var current = AppInfo.Version;
                var cur3 = new Version(current.Major, current.Minor, Math.Max(0, current.Build));
                var v3 = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
                if (v3 <= cur3) return null;
                return new UpdateInfo
                {
                    Version = v3,
                    Url = rel.Url,
                    Setup = FindFile(rel, n => n.StartsWith("SalahTimer-Setup", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)),
                    Portable = FindFile(rel, n => string.Equals(n, "SalahTimer.exe", StringComparison.OrdinalIgnoreCase)),
                };
            }
        }

        // --- Location ---------------------------------------------------------

        [DataContract]
        private sealed class NominatimResult
        {
            [DataMember(Name = "address")] public NominatimAddress Address { get; set; }
        }

        [DataContract]
        private sealed class NominatimAddress
        {
            [DataMember(Name = "city")] public string City { get; set; }
            [DataMember(Name = "town")] public string Town { get; set; }
            [DataMember(Name = "village")] public string Village { get; set; }
            [DataMember(Name = "suburb")] public string Suburb { get; set; }
            [DataMember(Name = "state")] public string State { get; set; }
            [DataMember(Name = "country")] public string Country { get; set; }
        }

        /// <summary>
        /// Uses Windows location services, then names the place via OpenStreetMap Nominatim.
        /// Returns e.g. "Riffa, Bahrain", or null if location is off/denied/unavailable.
        /// Display only: prayer times always use the Bahrain timetable.
        /// </summary>
        public static async Task<string> DetectLocationAsync()
        {
            var coord = await Task.Run(() =>
            {
                using (var w = new GeoCoordinateWatcher(GeoPositionAccuracy.Default))
                {
                    if (!w.TryStart(false, TimeSpan.FromSeconds(10))) return null;
                    var deadline = DateTime.UtcNow.AddSeconds(10);
                    while (w.Position.Location.IsUnknown && DateTime.UtcNow < deadline) Thread.Sleep(250);
                    return w.Position.Location.IsUnknown ? null : w.Position.Location;
                }
            }).ConfigureAwait(false);

            if (coord == null)
            {
                Log.Warn("Location unavailable (Windows location off, denied, or no fix)");
                return null;
            }

            var url = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "https://nominatim.openstreetmap.org/reverse?format=json&zoom=10&accept-language=en&lat={0:F3}&lon={1:F3}",
                coord.Latitude, coord.Longitude);
            var bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
            var res = (NominatimResult)new DataContractJsonSerializer(typeof(NominatimResult)).ReadObject(new MemoryStream(bytes));
            var a = res?.Address;
            if (a == null) return null;

            var place = a.City ?? a.Town ?? a.Village ?? a.Suburb ?? a.State;
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(place)) sb.Append(place);
            if (!string.IsNullOrWhiteSpace(a.Country)) sb.Append(sb.Length > 0 ? ", " : "").Append(a.Country);
            return sb.Length > 0 ? sb.ToString() : null;
        }
    }
}
