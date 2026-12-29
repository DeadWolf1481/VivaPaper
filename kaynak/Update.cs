using System;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VivaPaper
{
    /// <summary>GitHub'da daha yeni bir sürüm var mı, ona bakar. Kendiliğinden hiçbir şey indirmez ve çalıştırmaz.</summary>
    public static class Update
    {
        public const string Page = "https://github.com/DeadWolf1481/VivaPaper/releases/latest";
        const string Api = "https://api.github.com/repos/DeadWolf1481/VivaPaper/releases/latest";
        public static readonly Version Current = typeof(Update).Assembly.GetName().Version;

        /// <summary>Yeni sürüm varsa numarası; yoksa ya da bakılamadıysa null. İnternet yoksa kimse rahatsız edilmez.</summary>
        public static async Task<Version> Newer()
        {
            try
            {
                using (var limit = new CancellationTokenSource(15000))
                using (HttpResponseMessage r = await Discover.Http.GetAsync(Api, limit.Token))
                {
                    if (!r.IsSuccessStatusCode) return null;
                    Match m = Regex.Match(Json.Text(Json.Parse(await r.Content.ReadAsStringAsync()), "tag_name", ""), @"^v?(\d{1,4}\.\d{1,4}\.\d{1,4})$");
                    if (!m.Success) return null;
                    var latest = new Version(m.Groups[1].Value + ".0");
                    return latest > Current ? latest : null;
                }
            }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (FormatException) { }
            return null;
        }
    }
}
