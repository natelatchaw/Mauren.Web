using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Discord.Interactions;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Extension methods for <see cref="InteractionService"/>.
/// </summary>
internal static class InteractionServiceExtensions
{
    private const BindingFlags InternalInstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly FieldInfo? ModuleDefsField =
        typeof(InteractionService).GetField("_moduleDefs", InternalInstanceFlags);

    private static readonly FieldInfo? SlashCommandMapField =
        typeof(InteractionService).GetField("_slashCommandMap", InternalInstanceFlags);

    private static readonly FieldInfo? ContextCommandMapsField =
        typeof(InteractionService).GetField("_contextCommandMaps", InternalInstanceFlags);

    private static readonly FieldInfo? ComponentCommandMapField =
        typeof(InteractionService).GetField("_componentCommandMap", InternalInstanceFlags);

    private static readonly FieldInfo? AutocompleteCommandMapField =
        typeof(InteractionService).GetField("_autocompleteCommandMap", InternalInstanceFlags);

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

    private static void RemoveFromCommandMap<TCommand>(Object? commandMap, TCommand command)
    {
        MethodInfo? removeMethod = commandMap?.GetType().GetMethod("RemoveCommand", [typeof(TCommand)]);
        if (commandMap is null || removeMethod is null)
        {
            return;
        }

        removeMethod.Invoke(commandMap, [command]);
    }
}
