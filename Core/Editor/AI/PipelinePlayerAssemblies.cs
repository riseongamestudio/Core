using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace RiseOn.Utility.Editor {
    internal sealed class PipelinePlayerAssemblies : IFilterBuildAssemblies {
        public int callbackOrder => int.MaxValue;
        public string[] OnFilterAssemblies(BuildOptions options, string[] assemblies) {
            if (assemblies.Any(path => Path.GetFileName(path).Equals("Unity.Pipeline.dll", StringComparison.OrdinalIgnoreCase))) return assemblies;
            return assemblies.Where(path => !Path.GetFileName(path).Equals("Unity.Pipeline.Attributes.dll", StringComparison.OrdinalIgnoreCase)).ToArray();
        }
    }
}