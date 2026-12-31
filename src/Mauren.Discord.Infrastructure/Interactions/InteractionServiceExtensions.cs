using System.Collections.Generic;
using System.Linq;
using System;
using Discord.Interactions;
using Discord.WebSocket;
using Discord;

namespace Mauren.Discord.Infrastructure.Interactions;

/// <summary>
/// Extension methods for <see cref="InteractionService"/>.
/// </summary>
public static class Extensions
{
    /// <param name="interactionService">The interaction service to search.</param>
    extension(InteractionService interactionService)
    {
        /// <summary>
        /// Searches registered modal commands for one matching the submitted modal's custom ID.
        /// </summary>
        /// <param name="socketModal">The submitted modal interaction.</param>
        /// <returns>A <see cref="SearchResult{T}"/> containing the matching <see cref="ModalCommandInfo"/> or an error.</returns>
        public SearchResult<ModalCommandInfo> SearchModalCommand(SocketModal socketModal)
        {
            return interactionService.SearchModalCommand(socketModal.Data.CustomId);
        }

        /// <summary>
        /// Searches registered modal commands for one matching the specified modal custom ID.
        /// </summary>
        /// <param name="customId">The modal custom ID to match.</param>
        /// <returns>A <see cref="SearchResult{T}"/> containing the matching <see cref="ModalCommandInfo"/> or an error.</returns>
        public SearchResult<ModalCommandInfo> SearchModalCommand(String customId)
        {
            List<ModalCommandInfo> matches = interactionService.ModalCommands
                .Where(modalCommandInfo => String.Equals(modalCommandInfo.Name, customId, StringComparison.Ordinal))
                .ToList();

            // Switch by number of matches
            return matches.Count switch
            {
                // No matches found
                0 => SearchResult<ModalCommandInfo>.FromError(
                    new InvalidOperationException($"No modal handler found for CustomId '{customId}'")),

                // One match found
                1 => SearchResult<ModalCommandInfo>.FromSuccess(String.Empty, matches[0]),

                // Multiple matches found
                _ => SearchResult<ModalCommandInfo>.FromError(
                    new InvalidOperationException(
                        $"Ambiguous modal lookup for CustomId '{customId}': matched {matches.Count} handlers across [{String.Join(", ", matches.Select(match => $"{match.Module.Name}.{match.MethodName}"))}]")),
            };
        }

        /// <summary>
        /// Searches registered slash commands for one matching an incoming autocomplete interaction
        /// whose focused parameter defines an <see cref="IAutocompleteHandler"/>.
        /// </summary>
        /// <param name="autocompleteInteraction">The incoming autocomplete interaction.</param>
        /// <returns>A <see cref="SearchResult{T}"/> containing the matching <see cref="SlashCommandInfo"/> or an error.</returns>
        public SearchResult<SlashCommandInfo> SearchAutocompleteSlashCommand(
            IAutocompleteInteraction autocompleteInteraction)
        {
            ArgumentNullException.ThrowIfNull(autocompleteInteraction);

            IAutocompleteInteractionData data = autocompleteInteraction.Data;
            String? focusedOptionName = data.Current?.Name;
            if (String.IsNullOrWhiteSpace(focusedOptionName))
            {
                return SearchResult<SlashCommandInfo>.FromError(
                    new InvalidOperationException(
                        $"No focused autocomplete option found for command '{data.CommandName}'"));
            }

            List<String> requestedPath = GetAutocompleteCommandPath(data);
            String fullCommandName = String.Join(' ', requestedPath);

            List<SlashCommandInfo> matches = interactionService.SlashCommands
                .Where(slashCommandInfo =>
                    SequenceEqualsIgnoreCase(GetSlashCommandPath(slashCommandInfo), requestedPath) &&
                    slashCommandInfo.Parameters.Any(parameter =>
                        String.Equals(parameter.Name, focusedOptionName, StringComparison.OrdinalIgnoreCase) &&
                        parameter.AutocompleteHandler is not null))
                .ToList();

            return matches.Count switch
            {
                0 => SearchResult<SlashCommandInfo>.FromError(
                    new InvalidOperationException(
                        $"No slash command parameter autocomplete handler found for {fullCommandName} {focusedOptionName}")),

                1 => SearchResult<SlashCommandInfo>.FromSuccess(String.Empty, matches[0]),

                _ => SearchResult<SlashCommandInfo>.FromError(
                    new InvalidOperationException(
                        $"Ambiguous autocomplete lookup for '{fullCommandName} {focusedOptionName}': matched {matches.Count} handlers across [{String.Join(", ", matches.Select(match => $"{match.Module.Name}.{match.MethodName}"))}]")),
            };
        }

        /// <summary>
        /// Resolves the <see cref="ModuleInfo"/> handling an incoming autocomplete interaction,
        /// checking registered <see cref="AutocompleteCommandInfo"/> handlers first and falling back
        /// to slash command parameters decorated with an <see cref="IAutocompleteHandler"/>.
        /// </summary>
        /// <param name="autocompleteInteraction">The incoming autocomplete interaction.</param>
        /// <param name="errorReason">When this method returns <see langword="null"/>, contains the combined lookup failure reason.</param>
        /// <returns>The owning <see cref="ModuleInfo"/> if found; otherwise, <see langword="null"/>.</returns>
        public ModuleInfo? ResolveAutocompleteModule(
            IAutocompleteInteraction autocompleteInteraction,
            out String? errorReason)
        {
            ArgumentNullException.ThrowIfNull(autocompleteInteraction);

            SearchResult<AutocompleteCommandInfo> autocompleteSearchResult =
                interactionService.SearchAutocompleteCommand(autocompleteInteraction);
            if (autocompleteSearchResult.IsSuccess)
            {
                errorReason = null;
                return autocompleteSearchResult.Command.Module;
            }

            SearchResult<SlashCommandInfo> slashSearchResult =
                interactionService.SearchAutocompleteSlashCommand(autocompleteInteraction);
            if (slashSearchResult.IsSuccess)
            {
                errorReason = null;
                return slashSearchResult.Command.Module;
            }

            errorReason = $"{autocompleteSearchResult.ErrorReason}; {slashSearchResult.ErrorReason}";
            return null;
        }
    }

    /// <summary>
    /// Extracts the full command path segments (top-level name, optional subgroup, and subcommand) from autocomplete data.
    /// </summary>
    /// <param name="data">The incoming autocomplete interaction data.</param>
    /// <returns>The ordered list of command path segments.</returns>
    private static List<String> GetAutocompleteCommandPath(IAutocompleteInteractionData data)
    {
        List<String> path = [data.CommandName];
        if (data.Options is null)
        {
            return path;
        }

        foreach (AutocompleteOption option in data.Options)
        {
            if (option.Type is ApplicationCommandOptionType.SubCommandGroup or ApplicationCommandOptionType.SubCommand)
            {
                path.Add(option.Name);
            }
        }

        return path;
    }

    /// <summary>
    /// Extracts the full command path segments for a registered <see cref="SlashCommandInfo"/>.
    /// </summary>
    /// <param name="slashCommandInfo">The registered slash command metadata.</param>
    /// <returns>The ordered list of command path segments.</returns>
    private static List<String> GetSlashCommandPath(SlashCommandInfo slashCommandInfo)
    {
        List<String> path = [];
        if (!slashCommandInfo.IgnoreGroupNames)
        {
            ModuleInfo? current = slashCommandInfo.Module;
            while (current is not null)
            {
                if (current.IsSlashGroup && !String.IsNullOrWhiteSpace(current.SlashGroupName))
                {
                    path.Add(current.SlashGroupName);
                }

                current = current.Parent;
            }

            path.Reverse();
        }

        path.Add(slashCommandInfo.Name);
        return path;
    }

    /// <summary>
    /// Compares two string sequences element-by-element using <see cref="StringComparison.OrdinalIgnoreCase"/>.
    /// </summary>
    /// <param name="left">The first string sequence.</param>
    /// <param name="right">The second string sequence.</param>
    /// <returns><see langword="true"/> if both sequences have the same length and matching elements; otherwise, <see langword="false"/>.</returns>
    private static Boolean SequenceEqualsIgnoreCase(IReadOnlyList<String> left, IReadOnlyList<String> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (Int32 i = 0; i < left.Count; i++)
        {
            if (!String.Equals(left[i], right[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
