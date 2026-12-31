using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Discord.Interactions;
using Mauren.Discord.Infrastructure.Modules;

namespace Mauren.Discord.Infrastructure.Interactions;

/// <summary>
/// Extension methods for resolving declaring assemblies from <see cref="SlashCommandInfo"/>.
/// </summary>
internal static class SlashCommandInfoExtensions
{
    extension(SlashCommandInfo slashCommandInfo)
    {
        /// <summary>
        /// Attempts to resolve the declaring <see cref="Assembly"/> for <paramref name="slashCommandInfo"/>.
        /// </summary>
        /// <param name="moduleRegistry">The module registry tracking loaded module CLR types.</param>
        /// <param name="assembly">When this method returns <see langword="true"/>, contains the declaring assembly.</param>
        /// <returns><see langword="true"/> if the assembly was resolved; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetAssembly(IModuleRegistry moduleRegistry,
            [NotNullWhen(true)] out Assembly? assembly)
        {
            ModuleInfo thisModuleInfo = slashCommandInfo.Module;
            ModuleInfo rootModuleInfo = slashCommandInfo.Module;
            while (rootModuleInfo.Parent is not null)
            {
                rootModuleInfo = rootModuleInfo.Parent;
            }

            Boolean hasModuleType = moduleRegistry.TryGetModuleType(thisModuleInfo, out Type? moduleType) ||
                                    moduleRegistry.TryGetModuleType(rootModuleInfo, out moduleType);

            assembly = moduleType?.Assembly;
            return hasModuleType;
        }
    }
}

/// <summary>
/// Extension methods for resolving declaring assemblies from <see cref="ModuleInfo"/>.
/// </summary>
internal static class ModuleInfoExtensions
{
    extension(ModuleInfo moduleInfo)
    {
        /// <summary>
        /// Attempts to resolve the declaring <see cref="Assembly"/> for <paramref name="moduleInfo"/>.
        /// </summary>
        /// <param name="moduleRegistry">The module registry tracking loaded module CLR types.</param>
        /// <param name="assembly">When this method returns <see langword="true"/>, contains the declaring assembly.</param>
        /// <returns><see langword="true"/> if the assembly was resolved; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetAssembly(IModuleRegistry moduleRegistry,
            [NotNullWhen(true)] out Assembly? assembly)
        {
            moduleRegistry.TryGetModuleType(moduleInfo, out Type? moduleType);
            assembly = moduleType?.Assembly;
            return assembly != null;
        }
    }
}