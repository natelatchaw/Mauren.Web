using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Discord;
using Discord.Interactions;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Extension methods for resolving <see cref="CommandMetadata"/> from <see cref="IModuleRegistry"/>.
/// </summary>
internal static class ModuleRegistryExtensions
{
    extension(IModuleRegistry moduleRegistry)
    {
        /// <summary>
        /// Attempts to resolve the declaring <see cref="Assembly"/> for <paramref name="moduleInfo"/>,
        /// walking <see cref="ModuleInfo.Parent"/> if the module is a nested submodule.
        /// </summary>
        /// <param name="moduleInfo">The Discord interaction module.</param>
        /// <param name="assembly">When this method returns <see langword="true"/>, contains the declaring assembly.</param>
        /// <returns><see langword="true"/> if the declaring assembly was resolved; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetAssembly(ModuleInfo moduleInfo, [NotNullWhen(true)] out Assembly? assembly)
        {
            ModuleInfo? currentModuleInfo = moduleInfo;
            while (currentModuleInfo is not null)
            {
                if (moduleRegistry.TryGetModuleType(currentModuleInfo, out Type? moduleType))
                {
                    assembly = moduleType.Assembly;
                    return true;
                }

                currentModuleInfo = currentModuleInfo.Parent;
            }

            assembly = null;
            return false;
        }

        /// <summary>
        /// Attempts to build <see cref="CommandMetadata"/> for a slash-group <see cref="ModuleInfo"/>.
        /// </summary>
        /// <param name="moduleInfo">The Discord interaction module.</param>
        /// <param name="commandMetadata">When this method returns <see langword="true"/>, contains the resolved metadata.</param>
        /// <returns><see langword="true"/> if <paramref name="moduleInfo"/> is a tracked slash group; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetMetadata(ModuleInfo moduleInfo,
            [NotNullWhen(true)] out CommandMetadata? commandMetadata)
        {
            // Validate ModuleInfo is registered via a valid Assembly
            if (!moduleRegistry.TryGetAssembly(moduleInfo, out Assembly? assembly) ||
                assembly.GetName() is not { } assemblyName ||
                String.IsNullOrWhiteSpace(assemblyName.Name))
            {
                commandMetadata = null;
                return false;
            }

            // Validate ModuleInfo is a SlashGroup with a valid name
            if (!moduleInfo.IsSlashGroup ||
                String.IsNullOrWhiteSpace(moduleInfo.SlashGroupName))
            {
                commandMetadata = null;
                return false;
            }

            commandMetadata = new SlashGroupMetadata(
                AssemblyName: assemblyName.Name,
                Name: moduleInfo.SlashGroupName);
            return true;
        }

        /// <summary>
        /// Attempts to build <see cref="CommandMetadata"/> for a <see cref="SlashCommandInfo"/>.
        /// </summary>
        /// <param name="slashCommandInfo">The slash command metadata.</param>
        /// <param name="commandMetadata">When this method returns <see langword="true"/>, contains the resolved metadata.</param>
        /// <returns><see langword="true"/> if the owning module is tracked; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetMetadata(SlashCommandInfo slashCommandInfo,
            [NotNullWhen(true)] out CommandMetadata? commandMetadata)
        {
            ModuleInfo moduleInfo = slashCommandInfo.Module;

            // Validate ModuleInfo is registered via a valid Assembly
            if (!moduleRegistry.TryGetAssembly(moduleInfo, out Assembly? assembly) ||
                assembly.GetName() is not { } assemblyName ||
                String.IsNullOrWhiteSpace(assemblyName.Name))
            {
                commandMetadata = null;
                return false;
            }

            // If the SlashCommandInfo is a grouped command
            if (moduleInfo.IsSlashGroup &&
                !slashCommandInfo.IgnoreGroupNames &&
                !String.IsNullOrWhiteSpace(moduleInfo.SlashGroupName))
            {
                commandMetadata = new SlashSubCommandMetadata(
                    AssemblyName: assemblyName.Name,
                    GroupName: moduleInfo.SlashGroupName,
                    Name: slashCommandInfo.Name);
            }
            // If the SlashCommandInfo is a standalone command
            else
            {
                commandMetadata = new SlashCommandMetadata(
                    AssemblyName: assemblyName.Name,
                    Name: slashCommandInfo.Name);
            }

            return true;
        }

        /// <summary>
        /// Attempts to build <see cref="CommandMetadata"/> for a <see cref="ContextCommandInfo"/>.
        /// </summary>
        /// <param name="contextCommandInfo">The context-menu command metadata.</param>
        /// <param name="commandMetadata">When this method returns <see langword="true"/>, contains the resolved metadata.</param>
        /// <returns><see langword="true"/> if the owning module is tracked; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetMetadata(ContextCommandInfo contextCommandInfo,
            [NotNullWhen(true)] out CommandMetadata? commandMetadata)
        {
            ModuleInfo moduleInfo = contextCommandInfo.Module;
            if (!moduleRegistry.TryGetAssembly(moduleInfo, out Assembly? assembly) ||
                assembly.GetName() is not { } assemblyName ||
                String.IsNullOrWhiteSpace(assemblyName.Name))
            {
                commandMetadata = null;
                return false;
            }

            commandMetadata = contextCommandInfo.CommandType switch
            {
                ApplicationCommandType.User => new UserCommandMetadata(
                    AssemblyName: assemblyName.Name,
                    Name: contextCommandInfo.Name),

                ApplicationCommandType.Message => new MessageCommandMetadata(
                    AssemblyName: assemblyName.Name,
                    Name: contextCommandInfo.Name),

                _ => throw new NotSupportedException($"Command type {contextCommandInfo.CommandType} is not supported."),
            };

            return true;
        }
    }
}