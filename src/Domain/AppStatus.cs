using System;

namespace Ahenk.Domain
{
    internal enum PlaybackStatusKind
    {
        Idle,
        Connecting,
        Playing,
        Paused,
        Stopped,
        PlaybackError
    }

    internal enum LyricsStatusKind
    {
        Idle,
        Loading,
        Ready,
        Estimated,
        Instrumental,
        PlainText,
        Missing,
        NetworkError,
        InvalidFile,
        PermissionDenied,
        SaveError
    }

    internal enum NotificationSeverity
    {
        Info,
        Success,
        Warning,
        Error
    }

    internal enum NotificationCategory
    {
        System,
        Playback,
        Lyrics,
        Theme,
        Display
    }

    [Flags]
    internal enum RecoveryAction
    {
        None = 0,
        RetryLookup = 1,
        SelectLrc = 2,
        RetrySave = 4,
        OpenSpotify = 8,
        ShowDetails = 16
    }

    internal sealed class AppNotification
    {
        public NotificationSeverity Severity { get; set; }
        public NotificationCategory Category { get; set; }
        public string Message { get; set; }
        public string Detail { get; set; }
        public RecoveryAction Actions { get; set; }
        public LyricsStatusKind LyricsKind { get; set; }
        public PlaybackStatusKind PlaybackKind { get; set; }

        public AppNotification()
        {
            Severity = NotificationSeverity.Info;
            Category = NotificationCategory.System;
            Message = "";
            Detail = "";
            Actions = RecoveryAction.None;
            LyricsKind = LyricsStatusKind.Idle;
            PlaybackKind = PlaybackStatusKind.Idle;
        }
    }
}
