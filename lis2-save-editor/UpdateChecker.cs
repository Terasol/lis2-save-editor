using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace lis2_save_editor
{
    public class UpdateCheckingResult
    {
        public Version ServerVersion { get; set; }

        public Version LocalVersion { get; set; }

        public bool CanBeUpdated { get; set; }
    }

    public static class UpdateChecker
    {
        private const string GetVersionUrl = "https://api.github.com/repos/ladosha/lis2-save-editor/tags";
        private const string DownloadUpdateUrl = "https://github.com/ladosha/lis2-save-editor/releases";

        public static void VisitDownloadPage()
        {
            // Process.Start(url) only opened URLs on .NET Framework; launch the shell's start command instead.
            Process.Start("cmd", "/c start \"\" \"" + DownloadUpdateUrl + "\"");
        }

        public static async Task<UpdateCheckingResult> CheckForUpdates()
        {
            try
            {
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("lis2-save-editor");
                    var latestVersionStr = await client.GetStringAsync(GetVersionUrl);
                    var latestVersionObj = (JsonConvert.DeserializeObject<JArray>(latestVersionStr))[0]["name"].ToString().Remove(0, 1);
                    Version latestVersion;
                    if (!Version.TryParse(latestVersionObj, out latestVersion))
                    {
                        return null;
                    }

                    var currentVersion = Program.GetApplicationVersion();

                    return new UpdateCheckingResult
                    {
                        ServerVersion = latestVersion,
                        LocalVersion = currentVersion,
                        CanBeUpdated = latestVersion.CompareTo(currentVersion) == 1
                    };
                }
            }
            // Unable to retrieve latest version from server
            catch (HttpRequestException)
            {
                return null;
            }
        }
    }
}
