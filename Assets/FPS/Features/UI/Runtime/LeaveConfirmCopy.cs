namespace FPS
{
    /// <summary>
    /// F1 (approved 2026-11-26): Leave match asks first. The host's leave ends the session for
    /// everyone (NetworkGameManager.Disconnect shuts the server down), a client's leave does not.
    /// </summary>
    public readonly struct LeaveConfirmCopy
    {
        public readonly string Title, Body, Confirm, Hint;
        public readonly bool Destructive;

        private LeaveConfirmCopy(string title, string body, string confirm, string hint, bool destructive = true)
        { Title = title; Body = body; Confirm = confirm; Hint = hint; Destructive = destructive; }

        internal static LeaveConfirmCopy ForDisplay(string countdown) =>
            new LeaveConfirmCopy("Keep these display settings?", countdown, "Keep", "Revert", destructive: false);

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

        /// <summary>QA D7-03: the host ends the session from the debrief.</summary>
        public static LeaveConfirmCopy ForDebrief(int teammates)
        {
            string body = teammates switch
            {
                <= 0 => "You are the host. Ending the session returns you to the menu.",
                1 => "You are the host. Ending the session returns your teammate to the menu.",
                _ => $"You are the host. Ending the session returns all {teammates} teammates to the menu."
            };
            return new LeaveConfirmCopy("End session?", body, "End session", "Stay on the debrief.");
        }

        /// <summary>QA D3-08: the host closes a lobby that still has teammates.</summary>
        public static LeaveConfirmCopy ForLobby(int teammates)
        {
            string body = teammates == 1
                ? "You are the host. Leaving closes the room for your teammate."
                : $"You are the host. Leaving closes the room for your {teammates} teammates.";
            return new LeaveConfirmCopy("End session?", body, "End session", "Stay in the lobby.");
        }
    }
}
