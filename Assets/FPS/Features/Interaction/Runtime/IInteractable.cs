using Unity.Netcode;

namespace FPS
{
    public interface IInteractable
    {
        string GetInteractText();
        void Interact(NetworkObject interactorObject);
        bool CanInteract { get; }
    }

    /// <summary>Optional inspection surface for authored objects visible before prerequisites are met.</summary>
    public interface ILockedInteractable
    {
        bool CanInspect { get; }
        string GetLockedText();
        void TrackLockedObjective();
    }

    /// <summary>
    /// Client-facing bridge for interactions whose result must be decided by the server.
    /// Implementations must treat this call as a request, never as local authority.
    /// </summary>
    public interface INetworkInteractable : IInteractable
    {
        void RequestNetworkInteraction(NetworkObject interactorObject);
    }
}
