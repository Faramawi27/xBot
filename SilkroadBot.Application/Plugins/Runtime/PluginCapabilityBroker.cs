using System.Text.Json;
using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>
/// Handles permission-checked Python plugin capabilities. Character and skill reads are scoped
/// to verified client sessions; UI panel publishing is bounded and declarative.
/// </summary>
public sealed class PluginCapabilityBroker
{
    public const string CharacterGetCurrent = "character.get_current";
    public const string SkillsGetCurrent = "skills.get_current";
    public const string UiPublish = "ui.publish";

    private readonly PluginPermissionGrantStore _grants;
    private readonly CharacterSessionStateStore _characters;
    private readonly CharacterSkillPresentationService _skills;
    private readonly PluginUiPanelStore? _uiPanels;

    public PluginCapabilityBroker(
        PluginPermissionGrantStore grants,
        CharacterSessionStateStore characters,
        CharacterSkillPresentationService skills,
        PluginUiPanelStore? uiPanels = null)
    {
        _grants = grants ?? throw new ArgumentNullException(nameof(grants));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        _skills = skills ?? throw new ArgumentNullException(nameof(skills));
        _uiPanels = uiPanels;
    }

    public PluginIpcEnvelope Handle(string pluginId, PluginIpcEnvelope request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentNullException.ThrowIfNull(request);
        if (request.MessageType != PluginIpcMessageType.Request ||
            !string.Equals(request.PluginId, pluginId, StringComparison.Ordinal))
            return Error(request, "INVALID_REQUEST", "The request envelope is invalid.");

        try
        {
            if (request.Payload.ValueKind != JsonValueKind.Object ||
                !request.Payload.TryGetProperty("capability", out var capabilityElement) ||
                capabilityElement.ValueKind != JsonValueKind.String)
                return Error(request, "INVALID_ARGUMENTS", "A capability is required.");

            var capability = capabilityElement.GetString();
            if (capability == UiPublish)
            {
                if (!_grants.IsGranted(pluginId, PluginPermission.UiPanel))
                    return Error(request, "PERMISSION_DENIED", "UiPanel permission is required.");
                if (_uiPanels is null)
                    return Error(request, "CAPABILITY_NOT_SUPPORTED", "Plugin panels are not available.");
                if (!request.Payload.TryGetProperty("panel", out var panelElement))
                    return Error(request, "INVALID_ARGUMENTS", "A panel definition is required.");
                var panel = _uiPanels.Publish(pluginId, panelElement);
                return Success(request, new { title = panel.Title, itemCount = panel.Items.Count, actionCount = panel.Actions.Count, controlCount = panel.Controls.Count });
            }

            if (!request.Payload.TryGetProperty("sessionId", out var sessionElement) ||
                sessionElement.ValueKind != JsonValueKind.String ||
                !Guid.TryParse(sessionElement.GetString(), out var sessionId) ||
                sessionId == Guid.Empty)
                return Error(request, "INVALID_ARGUMENTS", "A valid sessionId is required for this capability.");

            switch (capability)
            {
                case CharacterGetCurrent:
                    if (!_grants.IsGranted(pluginId, PluginPermission.CharacterRead))
                        return Error(request, "PERMISSION_DENIED", "CharacterRead permission is required.");
                    var character = _characters.GetCurrent(sessionId);
                    return Success(request, new
                    {
                        loginState = character.LoginState.ToString(),
                        characterName = character.CharacterName,
                        serverName = character.ServerName,
                        capturedAt = character.CapturedAt
                    });

                case SkillsGetCurrent:
                    if (!_grants.IsGranted(pluginId, PluginPermission.SkillsRead))
                        return Error(request, "PERMISSION_DENIED", "SkillsRead permission is required.");
                    var skills = _skills.GetCurrent(sessionId);
                    if (skills is null)
                        return Error(request, "NOT_AVAILABLE", "No learned-skill snapshot is available for this session.");
                    return Success(request, new
                    {
                        characterName = skills.CharacterName,
                        capturedAt = skills.CapturedAt,
                        skills = skills.Skills.Select(skill => new
                        {
                            skillId = skill.SkillId,
                            level = skill.Level,
                            name = skill.Name,
                            icon = skill.UiIconFile
                        }).ToArray()
                    });

                default:
                    return Error(request, "CAPABILITY_NOT_SUPPORTED", "The requested capability is not supported.");
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return Error(request, "INVALID_REQUEST", "The request could not be processed.");
        }
    }

    private static PluginIpcEnvelope Success(PluginIpcEnvelope request, object result) =>
        new(
            PluginIpcEnvelopeCodec.CurrentProtocolVersion,
            PluginIpcMessageType.Response,
            request.MessageId,
            request.PluginId,
            JsonSerializer.SerializeToElement(new { ok = true, result }));

    private static PluginIpcEnvelope Error(PluginIpcEnvelope request, string code, string message) =>
        new(
            PluginIpcEnvelopeCodec.CurrentProtocolVersion,
            PluginIpcMessageType.Error,
            request.MessageId,
            request.PluginId,
            JsonSerializer.SerializeToElement(new { ok = false, error = new { code, message } }));
}
