using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System;
using Discord;
using Discord.Interactions;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Extension methods for <see cref="InteractionService"/>.
/// </summary>
internal static class InteractionServiceExtensions
{
    /// <summary>
    /// Binding flags used to reflect non-public instance fields on <see cref="InteractionService"/>.
    /// </summary>
    private const BindingFlags InternalInstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>
    /// Reflected <c>_moduleDefs</c> field on <see cref="InteractionService"/>.
    /// </summary>
    private static readonly FieldInfo? ModuleDefsField =
        typeof(InteractionService).GetField("_moduleDefs", InternalInstanceFlags);

    /// <summary>
    /// Reflected <c>_slashCommandMap</c> field on <see cref="InteractionService"/>.
    /// </summary>
    private static readonly FieldInfo? SlashCommandMapField =
        typeof(InteractionService).GetField("_slashCommandMap", InternalInstanceFlags);

    /// <summary>
    /// Reflected <c>_contextCommandMaps</c> field on <see cref="InteractionService"/>.
    /// </summary>
    private static readonly FieldInfo? ContextCommandMapsField =
        typeof(InteractionService).GetField("_contextCommandMaps", InternalInstanceFlags);

    /// <summary>
    /// Reflected <c>_componentCommandMap</c> field on <see cref="InteractionService"/>.
    /// </summary>
    private static readonly FieldInfo? ComponentCommandMapField =
        typeof(InteractionService).GetField("_componentCommandMap", InternalInstanceFlags);

    /// <summary>
    /// Reflected <c>_autocompleteCommandMap</c> field on <see cref="InteractionService"/>.
    /// </summary>
    private static readonly FieldInfo? AutocompleteCommandMapField =
        typeof(InteractionService).GetField("_autocompleteCommandMap", InternalInstanceFlags);

    /// <summary>
    /// Reflected <c>_modalCommandMap</c> field on <see cref="InteractionService"/>.
    /// </summary>
    private static readonly FieldInfo? ModalCommandMapField =
        typeof(InteractionService).GetField("_modalCommandMap", InternalInstanceFlags);

    /// <summary>
    /// Removes <paramref name="moduleInfo"/> from <paramref name="interactionService"/> and purges
    /// any stale command-map and submodule entries left behind by Discord.Net 3.20.2's
    /// <see cref="InteractionService.RemoveModuleAsync(ModuleInfo)"/> implementation.
    /// </summary>
    /// <param name="interactionService">The interaction service owning the module.</param>
    /// <param name="moduleInfo">The module to remove.</param>
    /// <returns><see langword="true"/> if the module was removed; otherwise, <see langword="false"/>.</returns>
    internal static async Task<Boolean> RemoveModuleCleanlyAsync(
        this InteractionService interactionService,
        ModuleInfo moduleInfo)
    {
        ArgumentNullException.ThrowIfNull(interactionService);
        ArgumentNullException.ThrowIfNull(moduleInfo);

        Boolean removed = await interactionService.RemoveModuleAsync(moduleInfo).ConfigureAwait(false);
        if (!removed)
        {
            return false;
        }

        // Discord.Net 3.20.2's RemoveModuleInternal only removes the top-level module from _moduleDefs
        // and its top-level SlashCommands from _slashCommandMap, leaving context, component,
        // autocomplete, modal, and submodule entries behind.
        PurgeModuleTree(interactionService, moduleInfo, isRoot: true);
        return true;
    }

    /// <summary>
    /// Recursively removes <paramref name="moduleInfo"/> and its submodules from internal command maps.
    /// </summary>
    /// <param name="interactionService">The interaction service owning the module.</param>
    /// <param name="moduleInfo">The module whose command entries should be purged.</param>
    /// <param name="isRoot"><see langword="true"/> for the top-level module; otherwise, <see langword="false"/>.</param>
    private static void PurgeModuleTree(
        InteractionService interactionService,
        ModuleInfo moduleInfo,
        Boolean isRoot)
    {
        if (!isRoot)
        {
            if (ModuleDefsField?.GetValue(interactionService) is ISet<ModuleInfo> moduleDefs)
            {
                moduleDefs.Remove(moduleInfo);
            }

            PurgeCommandMap(interactionService, SlashCommandMapField, moduleInfo.SlashCommands);
        }

        PurgeContextCommandMaps(interactionService, moduleInfo.ContextCommands);
        PurgeCommandMap(interactionService, ComponentCommandMapField, moduleInfo.ComponentCommands);
        PurgeCommandMap(interactionService, AutocompleteCommandMapField, moduleInfo.AutocompleteCommands);
        PurgeCommandMap(interactionService, ModalCommandMapField, moduleInfo.ModalCommands);

        foreach (ModuleInfo subModule in moduleInfo.SubModules)
        {
            PurgeModuleTree(interactionService, subModule, isRoot: false);
        }
    }

    /// <summary>
    /// Removes all context-menu commands in <paramref name="commands"/> from <see cref="ContextCommandMapsField"/>.
    /// </summary>
    /// <param name="interactionService">The interaction service owning the context command maps.</param>
    /// <param name="commands">The context-menu commands to remove.</param>
    private static void PurgeContextCommandMaps(
        InteractionService interactionService,
        IReadOnlyList<ContextCommandInfo> commands)
    {
        if (ContextCommandMapsField is null || commands.Count == 0)
        {
            return;
        }

        if (ContextCommandMapsField.GetValue(interactionService) is not IDictionary contextMaps)
        {
            return;
        }

        foreach (ContextCommandInfo command in commands)
        {
            Object? commandMap = contextMaps[command.CommandType];
            RemoveFromCommandMap(commandMap, command);
        }
    }

    /// <summary>
    /// Removes all <paramref name="commands"/> from the command map stored in <paramref name="mapField"/>.
    /// </summary>
    /// <typeparam name="TCommand">The Discord.Net command info type.</typeparam>
    /// <param name="interactionService">The interaction service owning the command map.</param>
    /// <param name="mapField">The reflected command map field.</param>
    /// <param name="commands">The commands to remove from the map.</param>
    private static void PurgeCommandMap<TCommand>(
        InteractionService interactionService,
        FieldInfo? mapField,
        IReadOnlyCollection<TCommand> commands)
    {
        if (mapField is null || commands.Count == 0)
        {
            return;
        }

        Object? commandMap = mapField.GetValue(interactionService);
        foreach (TCommand command in commands)
        {
            RemoveFromCommandMap(commandMap, command);
        }
    }

    /// <summary>
    /// Invokes <c>RemoveCommand</c> on <paramref name="commandMap"/> for the specified <paramref name="command"/>.
    /// </summary>
    /// <typeparam name="TCommand">The Discord.Net command info type.</typeparam>
    /// <param name="commandMap">The internal command map instance.</param>
    /// <param name="command">The command instance to remove.</param>
    private static void RemoveFromCommandMap<TCommand>(Object? commandMap, TCommand command)
    {
        MethodInfo? removeMethod = commandMap?.GetType().GetMethod("RemoveCommand", [typeof(TCommand)]);
        if (commandMap is null || removeMethod is null)
        {
            return;
        }

        removeMethod.Invoke(commandMap, [command]);
    }

    /// <summary>
    /// Registers the specified interaction <paramref name="modules"/> either to a guild or globally.
    /// </summary>
    /// <param name="interactionService">The interaction service registering the modules.</param>
    /// <param name="guildId">The target guild identifier, or <see langword="null"/> for global registration.</param>
    /// <param name="deleteMissing">Whether to delete remote commands missing from <paramref name="modules"/>.</param>
    /// <param name="modules">The modules to register.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous registration operation.</returns>
    internal static Task AddModulesAsync(
        this InteractionService interactionService,
        UInt64? guildId,
        Boolean deleteMissing,
        IEnumerable<ModuleInfo> modules)
    {
        ModuleInfo[] array = [.. modules];
        return guildId.HasValue
            ? interactionService.AddModulesToGuildAsync(guildId.Value, deleteMissing, array)
            : interactionService.AddModulesGloballyAsync(deleteMissing, array);
    }

    /// <summary>
    /// Registers the specified standalone <paramref name="commands"/> either to a guild or globally.
    /// </summary>
    /// <param name="interactionService">The interaction service registering the commands.</param>
    /// <param name="guildId">The target guild identifier, or <see langword="null"/> for global registration.</param>
    /// <param name="deleteMissing">Whether to delete remote commands missing from <paramref name="commands"/>.</param>
    /// <param name="commands">The application commands to register.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous registration operation.</returns>
    internal static Task AddCommandsAsync(
        this InteractionService interactionService,
        UInt64? guildId,
        Boolean deleteMissing,
        IEnumerable<IApplicationCommandInfo> commands)
    {
        return guildId.HasValue
            ? interactionService.AddCommandsToGuildAsync(guildId.Value, deleteMissing, [.. commands.OfType<ICommandInfo>()])
            : interactionService.AddCommandsGloballyAsync(deleteMissing, [.. commands]);
    }

    /// <summary>
    /// Finds the loaded top-level slash-group <see cref="ModuleInfo"/> matching <paramref name="commandMetadata"/>.
    /// </summary>
    /// <param name="interactionService">The interaction service containing loaded modules.</param>
    /// <param name="moduleRegistry">The module registry tracking declaring assembly types.</param>
    /// <param name="commandMetadata">The metadata identifying the assembly and slash group name.</param>
    /// <returns>The matching <see cref="ModuleInfo"/> if found; otherwise, <see langword="null"/>.</returns>
    internal static ModuleInfo? FindModule(
        this InteractionService interactionService,
        IModuleRegistry moduleRegistry,
        CommandMetadata commandMetadata)
    {
        return commandMetadata switch
        {
            SlashGroupMetadata => interactionService.Modules
                .Where(module => !module.IsSubModule && module.IsSlashGroup)
                .Where(module => MatchesAssembly(moduleRegistry, module, commandMetadata.AssemblyName))
                .FirstOrDefault(module =>
                    String.Equals(module.SlashGroupName, commandMetadata.Name, StringComparison.OrdinalIgnoreCase)),

            _ => null,
        };
    }

    /// <summary>
    /// Finds the loaded standalone <see cref="IApplicationCommandInfo"/> matching <paramref name="commandMetadata"/>.
    /// </summary>
    /// <param name="interactionService">The interaction service containing loaded modules.</param>
    /// <param name="moduleRegistry">The module registry tracking declaring assembly types.</param>
    /// <param name="commandMetadata">The command metadata describing the assembly, type, and command name.</param>
    /// <returns>The matching <see cref="IApplicationCommandInfo"/> if found; otherwise, <see langword="null"/>.</returns>
    internal static IApplicationCommandInfo? FindCommand(
        this InteractionService interactionService,
        IModuleRegistry moduleRegistry,
        CommandMetadata commandMetadata)
    {
        ApplicationCommandType commandType = commandMetadata.Type.AsApplicationCommandType();

        foreach (ModuleInfo module in interactionService.Modules)
        {
            if (module.IsSubModule || !MatchesAssembly(moduleRegistry, module, commandMetadata.AssemblyName))
            {
                continue;
            }

            IApplicationCommandInfo? commandInfo = commandMetadata switch
            {
                SlashCommandMetadata when !module.IsSlashGroup => module.SlashCommands
                    .Where(command => command.CommandType == commandType)
                    .FirstOrDefault(command =>
                        String.Equals(command.Name, commandMetadata.Name, StringComparison.OrdinalIgnoreCase)),

                SlashCommandMetadata => module.SlashCommands
                    .Where(command => command.IgnoreGroupNames && command.CommandType == commandType)
                    .FirstOrDefault(command =>
                        String.Equals(command.Name, commandMetadata.Name, StringComparison.OrdinalIgnoreCase)),

                UserCommandMetadata or MessageCommandMetadata => module.ContextCommands
                    .Where(command => command.CommandType == commandType)
                    .FirstOrDefault(command =>
                        String.Equals(command.Name, commandMetadata.Name, StringComparison.OrdinalIgnoreCase)),

                _ => null,
            };

            if (commandInfo is not null)
            {
                return commandInfo;
            }
        }

        return null;
    }

    /// <summary>
    /// Determines whether the specified <paramref name="moduleInfo"/> belongs to the assembly named <paramref name="assemblyName"/>.
    /// </summary>
    /// <param name="moduleRegistry">The module registry tracking declaring assembly types.</param>
    /// <param name="moduleInfo">The Discord module metadata.</param>
    /// <param name="assemblyName">The simple assembly name to match against.</param>
    /// <returns><see langword="true"/> if the module's declaring type is in <paramref name="assemblyName"/>; otherwise, <see langword="false"/>.</returns>
    private static Boolean MatchesAssembly(IModuleRegistry moduleRegistry, ModuleInfo moduleInfo, String assemblyName)
    {
        return moduleRegistry.TryGetModuleType(moduleInfo, out Type? moduleType) &&
               String.Equals(moduleType.Assembly.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase);
    }
}
