using System;

namespace Mauren.Discord.Application.Features.Plugins;

public class PluginPageViewModel
{
    public required String Title { get; init; }
    public required String Path { get; init; }
    public String? Icon { get; init; }
}