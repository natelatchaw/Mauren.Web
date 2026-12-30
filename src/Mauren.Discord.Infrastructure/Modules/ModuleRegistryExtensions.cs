using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Discord;
using Discord.Interactions;
using Mauren.Discord.Core;
using Mauren.Discord.Infrastructure.Interactions;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Extension methods for resolving <see cref="CommandMetadata"/> from <see cref="IModuleRegistry"/>.
/// </summary>
internal static class ModuleRegistryExtensions
{
    extension(IModuleRegistry moduleRegistry)
    {
        /// <summary>
        /// Attempts to build <see cref="CommandMetadata"/> for a slash-group <see cref="ModuleInfo"/>.
        /// </summary>
        /// <param name="moduleInfo">The Discord interaction module.</param>
        /// <param name="commandMetadata">When this method returns <see langword="true"/>, contains the resolved metadata.</param>
        /// <returns><see langword="true"/> if <paramref name="moduleInfo"/> is a tracked slash group; otherwise, <see langword="false"/>.</returns>
        public Boolean TryGetMetadata(ModuleInfo moduleInfo,
            [NotNullWhen(true)] out CommandMetadata? commandMetadata)
        {
            if (!moduleRegistry.TryGetModuleType(moduleInfo, out Type? moduleType) ||
                moduleType.Assembly.GetName().Name is not { } assemblyName)
            {
                commandMetadata = null;
                return false;
            }

            if (moduleInfo.IsSlashGroup && !String.IsNullOrWhiteSpace(moduleInfo.SlashGroupName))
            {
                commandMetadata = new CommandMetadata(
                    AssemblyName: assemblyName,
                    CommandType: CommandType.Slash,
                    CommandName: moduleInfo.SlashGroupName,
                    SubCommandName: null);
                return true;
            }

            commandMetadata = null;
            return false;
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
            if (!moduleRegistry.TryGetModuleType(moduleInfo, out Type? moduleType) ||
                moduleType.Assembly.GetName().Name is not { } assemblyName)
            {
                commandMetadata = null;
                return false;
            }

            CommandType commandType = slashCommandInfo.CommandType switch
            {
                ApplicationCommandType.Slash => CommandType.Slash,
                ApplicationCommandType.User => CommandType.User,
                ApplicationCommandType.Message => CommandType.Message,
                _ => throw new NotSupportedException(),
            };
            Boolean isCommandGroup = moduleInfo.IsSlashGroup && !String.IsNullOrWhiteSpace(moduleInfo.SlashGroupName);
            String commandName = isCommandGroup ? moduleInfo.SlashGroupName : slashCommandInfo.Name;
            String? subCommandName = isCommandGroup ? slashCommandInfo.Name : null;

            commandMetadata = new CommandMetadata(
                AssemblyName: assemblyName,
                CommandType: commandType,
                CommandName: commandName,
                SubCommandName: subCommandName);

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
            if (!moduleRegistry.TryGetModuleType(moduleInfo, out Type? moduleType) ||
                moduleType.Assembly.GetName().Name is not { } assemblyName)
            {
                commandMetadata = null;
                return false;
            }

            CommandType commandType = contextCommandInfo.CommandType switch
            {
                ApplicationCommandType.Slash => CommandType.Slash,
                ApplicationCommandType.User => CommandType.User,
                ApplicationCommandType.Message => CommandType.Message,
                _ => throw new NotSupportedException(),
            };
            String commandName = contextCommandInfo.Name;
            String? subCommandName = null;

            commandMetadata = new CommandMetadata(
                AssemblyName: assemblyName,
                CommandType: commandType,
                CommandName: commandName,
                SubCommandName: subCommandName);

            return true;
        }
    }
}