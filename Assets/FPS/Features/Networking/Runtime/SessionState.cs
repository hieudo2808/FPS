using System.Threading.Tasks;
using System.Threading;
using System;

namespace FPS
{
    public enum SessionState : byte
    {
        Offline,
        StartingHost,
        Joining,
        Lobby,
        LoadingMatch,
        InMatch,
        Reconnecting,
        ShuttingDown,
        Failed
    }

    public enum MatchLoadingStage : byte
    {
        Hidden,
        LoadingScene,
        WaitingForSquad
    }

    public enum SessionFailureReason : byte
    {
        None,
        Busy,
        ServicesUnavailable,
        InvalidJoinCode,
        TransportStartFailed,
        ProtocolMismatch,
        BuildMismatch,
        SessionFull,
        MatchAlreadyStarted,
        InvalidReconnectToken,
        ReconnectExpired,
        DuplicateConnection,
        SceneLoadFailed,
        SceneLoadTimedOut,
        OperationTimedOut,
        Cancelled,
        HostUnavailable,
        Unknown
    }

    public enum SessionDisconnectReason : byte
    {
        UserLeft,
        HostEndedSession,
        HostUnavailable,
        Kicked,
        ProtocolRejected,
        ReconnectExpired,
        TransportFailure,
        SessionLost
    }

    public readonly struct SessionOperation
    {
        internal readonly int Version;
        public readonly CancellationToken Token;

        internal SessionOperation(int version, CancellationToken token)
        {
            Version = version;
            Token = token;
        }
    }

    public readonly struct SessionOperationResult
    {
        public readonly bool Succeeded;
        public readonly SessionFailureReason FailureReason;
        public readonly string Message;

        private SessionOperationResult(bool succeeded, SessionFailureReason failureReason, string message)
        {
            Succeeded = succeeded;
            FailureReason = failureReason;
            Message = message ?? string.Empty;
        }

        public static SessionOperationResult Success() => new(true, SessionFailureReason.None, string.Empty);
        public static SessionOperationResult Failure(SessionFailureReason reason, string message) => new(false, reason, message);
    }

    /// <summary>Awaits a task that has no cancellation of its own.</summary>
    internal static class TaskCancellation
    {
        internal static async Task AwaitWithCancellation(Task task, CancellationToken cancellationToken)
        {
            Task cancelled = Task.Delay(Timeout.Infinite, cancellationToken);
            if (await Task.WhenAny(task, cancelled) != task)
                throw new OperationCanceledException(cancellationToken);
            await task;
        }

        internal static async Task<T> AwaitWithCancellation<T>(Task<T> task, CancellationToken cancellationToken)
        {
            Task cancelled = Task.Delay(Timeout.Infinite, cancellationToken);
            if (await Task.WhenAny(task, cancelled) != task)
                throw new OperationCanceledException(cancellationToken);
            return await task;
        }
    }
}
