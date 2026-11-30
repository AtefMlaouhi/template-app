namespace Egma.Template.Api.Common;

using System.Net.Mime;

internal static class EndpointConstants
{
    internal const string ApplicationTypeJson = MediaTypeNames.Application.Json;

    internal static class Items
    {
        internal const string BaseRoute = "/items";
        internal const string Tag = nameof(Items);
        internal const string ItemId = "{itemId:guid}";
        internal const string GetAll = "";
        internal const string Create = "";
        internal const string Suggestions = "/suggestions";
        internal const string Get = $"/{ItemId}";
        internal const string Update = $"/{ItemId}";
        internal const string Delete = $"/{ItemId}";
    }

    internal static class OutboxArchive
    {
        internal const string BaseRoute = "/outbox-archive";
        internal const string Tag = "Outbox Archive";
        internal const string ArchiveId = "{archiveId:long}";
        internal const string MessageId = "{messageId:guid}";
        internal const string Get = $"/{ArchiveId}";
        internal const string GetByMessageId = $"/message/{MessageId}";
        internal const string Replay = $"/{ArchiveId}/replay";
    }
}
