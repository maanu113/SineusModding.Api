using System;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Networking;

namespace SineusModding.Api
{
    public enum UpdateCheckStatus
    {
        NotChecked,
        Checking,
        UpToDate,
        UpdateAvailable,
        Failed
    }

    public readonly struct UpdateCheckResult
    {
        public readonly UpdateCheckStatus Status;
        public readonly string LatestVersion;
        public readonly string ReleaseUrl;

        public UpdateCheckResult(UpdateCheckStatus status, string latestVersion, string releaseUrl)
        {
            Status = status;
            LatestVersion = latestVersion;
            ReleaseUrl = releaseUrl;
        }
    }

    /// <summary>
    /// Checks a mod's current version against the latest GitHub Release tag
    /// for a "owner/repo" GitHub project, once per game session. Each mod
    /// lives in its own repo (per the "one repo per mod" publishing setup),
    /// so this takes the repo coordinates per call rather than assuming a
    /// single shared repo.
    ///
    /// Runs over UnityWebRequest (no extra assembly references needed) via a
    /// MonoBehaviour-driven coroutine, since BepInEx plugins are themselves
    /// MonoBehaviours and can host the coroutine directly.
    /// </summary>
    public static class UpdateChecker
    {
        private static readonly ManualLogSource Log =
            BepInEx.Logging.Logger.CreateLogSource("SineusModding.Api.UpdateChecker");

        // Matches GitHub's release tag convention here: an optional leading
        // "v" followed by dotted numeric segments (v1.2.3, 1.2.3, v2.0).
        private static readonly Regex VersionPattern = new Regex(@"\d+(\.\d+)*", RegexOptions.Compiled);

        /// <summary>
        /// Starts an async check on the given MonoBehaviour (typically the
        /// BepInEx plugin instance itself). Calls onResult exactly once, on
        /// the main thread, when the check completes (success or failure).
        /// </summary>
        public static void CheckAsync(MonoBehaviour host, string githubOwner, string githubRepo, string currentVersion, Action<UpdateCheckResult> onResult)
        {
            if (host == null || string.IsNullOrEmpty(githubOwner) || string.IsNullOrEmpty(githubRepo))
            {
                onResult?.Invoke(new UpdateCheckResult(UpdateCheckStatus.Failed, null, null));
                return;
            }

            host.StartCoroutine(CheckCoroutine(githubOwner, githubRepo, currentVersion, onResult));
        }

        private static System.Collections.IEnumerator CheckCoroutine(string owner, string repo, string currentVersion, Action<UpdateCheckResult> onResult)
        {
            string url = $"https://api.github.com/repos/{owner}/{repo}/releases/latest";
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.SetRequestHeader("Accept", "application/vnd.github+json");
                // GitHub's REST API requires a User-Agent on every request.
                request.SetRequestHeader("User-Agent", $"{repo}-UpdateChecker");
                request.timeout = 10;

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Log.LogInfo($"[{repo}] Update check failed: {request.error}");
                    onResult?.Invoke(new UpdateCheckResult(UpdateCheckStatus.Failed, null, null));
                    yield break;
                }

                string latestTag = ExtractJsonStringField(request.downloadHandler.text, "tag_name");
                string releaseUrl = ExtractJsonStringField(request.downloadHandler.text, "html_url");

                if (string.IsNullOrEmpty(latestTag))
                {
                    Log.LogInfo($"[{repo}] Update check: response had no tag_name (repo may have no releases yet).");
                    onResult?.Invoke(new UpdateCheckResult(UpdateCheckStatus.Failed, null, null));
                    yield break;
                }

                bool isNewer = IsNewerVersion(currentVersion, latestTag);
                if (isNewer)
                {
                    Log.LogInfo($"[{repo}] Update available: {currentVersion} -> {latestTag}");
                }
                onResult?.Invoke(new UpdateCheckResult(
                    isNewer ? UpdateCheckStatus.UpdateAvailable : UpdateCheckStatus.UpToDate,
                    latestTag,
                    releaseUrl));
            }
        }

        /// <summary>Compares two dotted version strings numerically, tolerant of a leading "v" and missing trailing segments.</summary>
        public static bool IsNewerVersion(string currentVersion, string latestVersion)
        {
            Match currentMatch = VersionPattern.Match(currentVersion ?? string.Empty);
            Match latestMatch = VersionPattern.Match(latestVersion ?? string.Empty);
            if (!currentMatch.Success || !latestMatch.Success)
            {
                return false;
            }

            int[] current = ParseSegments(currentMatch.Value);
            int[] latest = ParseSegments(latestMatch.Value);
            int length = Mathf.Max(current.Length, latest.Length);

            for (int i = 0; i < length; i++)
            {
                int c = i < current.Length ? current[i] : 0;
                int l = i < latest.Length ? latest[i] : 0;
                if (l != c)
                {
                    return l > c;
                }
            }

            return false;
        }

        private static int[] ParseSegments(string dotted)
        {
            string[] parts = dotted.Split('.');
            var result = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int.TryParse(parts[i], out result[i]);
            }
            return result;
        }

        /// <summary>
        /// Minimal, dependency-free extraction of a single top-level string
        /// field from a JSON object - avoids pulling in a JSON library just
        /// for two fields off GitHub's release response.
        /// </summary>
        private static string ExtractJsonStringField(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            var pattern = new Regex($"\"{Regex.Escape(fieldName)}\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            Match match = pattern.Match(json);
            if (!match.Success)
            {
                return null;
            }

            return Regex.Unescape(match.Groups[1].Value);
        }
    }
}
