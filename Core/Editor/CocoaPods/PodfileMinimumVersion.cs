using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;

namespace RiseOn.Core.Editor {
    /// <summary>
    /// Raises the iOS deployment target of every pod to the game's own, in the Podfile of an iOS build.<br/>
    /// A pod names the oldest iOS it supports, and Xcode 27 refuses to build one below iOS 15.
    /// </summary>
    internal static class PodfileMinimumVersion {
        private const string Mark = "# RiseOn.Core: no pod targets an older iOS than the game.";

        // External Dependency Manager writes the Podfile at 40 and installs the pods at 50.
        [PostProcessBuild(45)]
        private static void OnPostprocessBuild(BuildTarget target, string buildPath) {
            var path = Path.Combine(buildPath, "Podfile");
            if (target is not BuildTarget.iOS || !File.Exists(path)) return;
            File.WriteAllText(path, Raise(File.ReadAllText(path), PlayerSettings.iOS.targetOSVersionString));
        }

        internal static string Raise(string podfile, string version) {
            if (podfile.Contains(Mark)) return podfile;
            // CocoaPods allows one post_install hook, so the lines go into the one that is there.
            var hook = Regex.Match(podfile, @"^[ \t]*post_install do \|(\w+)\|[^\n]*\n", RegexOptions.Multiline);
            return hook.Success
                ? podfile.Insert(hook.Index + hook.Length, Lines(hook.Groups[1].Value, version))
                : $"{podfile.TrimEnd()}\n\npost_install do |installer|\n{Lines("installer", version)}end\n";
        }

        private static string Lines(string installer, string version) => $@"  {Mark}
  {installer}.pods_project.targets.each do |target|
    target.build_configurations.each do |config|
      oldest = config.build_settings['IPHONEOS_DEPLOYMENT_TARGET']
      config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '{version}' if oldest && Gem::Version.new(oldest) < Gem::Version.new('{version}')
    end
  end
".Replace("\r\n", "\n");
    }
}