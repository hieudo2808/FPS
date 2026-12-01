namespace FPS
{
    /// <summary>
    /// F1 (approved 2026-11-26): Leave match asks first. The host's leave ends the session for
    /// everyone (NetworkGameManager.Disconnect shuts the server down), a client's leave does not.
    /// </summary>
    public readonly struct LeaveConfirmCopy
    {
        public readonly string Title, Body, Confirm, Hint;

        private LeaveConfirmCopy(string title, string body, string confirm, string hint)
        { Title = title; Body = body; Confirm = confirm; Hint = hint; }

        public static LeaveConfirmCopy For(bool isHost, int teammates)
        {
            if (!isHost)
                return new LeaveConfirmCopy("Leave the match?", "Your squad continues without you.", "Leave match",
                    "Leave the match. Your squad continues.");
            string body = teammates switch
            {
                <= 0 => "You are the host. Leaving ends the match.",
                1 => "You are the host. Leaving ends the match for your teammate.",
                _ => $"You are the host. Leaving ends the match for all {teammates} teammates."
            };
            return new LeaveConfirmCopy("End session?", body, "End session", "End the session for the whole squad.");
        }
    }
}
