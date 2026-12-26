using Unity.Netcode;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FPS
{
    /// <summary>The full-screen loading screen shown while a lobby, match or menu scene loads.</summary>
    public sealed class SceneLoadingOverlay
    {
        internal enum LoadingDestination { None, Lobby, Match, Synchronizing, Menu }
        private LoadingScreen loadingScreen;
        internal LoadingDestination loadingDestination;
        private NetworkSceneManager loadingSceneManager;
        private NetworkMatchStateManager loadingMatchState;
        private bool localMatchLoaded;

        private readonly NetworkGameManager game;

        public SceneLoadingOverlay(NetworkGameManager game) => this.game = game;

        internal void ShowSceneLoading(LoadingDestination destination)
        {
            if (loadingDestination != destination)
            {
                localMatchLoaded = false;
                loadingDestination = destination;
            }
            if (loadingScreen == null && game.loadingScreenPrefab != null)
                loadingScreen = Object.Instantiate(game.loadingScreenPrefab, game.transform).GetComponent<LoadingScreen>();
            if (loadingScreen != null) loadingScreen.Show();
        }

        internal void HideSceneLoading()
        {
            loadingDestination = LoadingDestination.None;
            localMatchLoaded = false;
            BindLoadingMatchState(null);
            if (loadingScreen != null) loadingScreen.Hide();
        }

        internal void BindLoadingSceneEvents()
        {
            var sceneManager = NetworkManager.Singleton?.SceneManager;
            if (sceneManager == loadingSceneManager) return;
            UnbindLoadingSceneEvents();
            loadingSceneManager = sceneManager;
            if (loadingSceneManager != null)
                loadingSceneManager.OnSceneEvent += HandleLoadingSceneEvent;
        }

        internal void UnbindLoadingSceneEvents()
        {
            if (loadingSceneManager != null)
                loadingSceneManager.OnSceneEvent -= HandleLoadingSceneEvent;
            loadingSceneManager = null;
        }

        private void HandleLoadingSceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.ClientId != NetworkManager.Singleton?.LocalClientId
                || loadingDestination == LoadingDestination.Menu) return;

            switch (sceneEvent.SceneEventType)
            {
                case SceneEventType.Load when sceneEvent.SceneName == game.lobbyScene:
                    ShowSceneLoading(LoadingDestination.Lobby);
                    break;
                case SceneEventType.Load when sceneEvent.SceneName == game.gameScene:
                    ShowSceneLoading(LoadingDestination.Match);
                    RefreshMatchLoading();
                    break;
                case SceneEventType.LoadComplete when sceneEvent.SceneName == game.lobbyScene && loadingDestination == LoadingDestination.Lobby:
                    HideSceneLoading();
                    break;
                case SceneEventType.LoadComplete when sceneEvent.SceneName == game.gameScene && loadingDestination == LoadingDestination.Match:
                    localMatchLoaded = true;
                    RefreshMatchLoading();
                    break;
                case SceneEventType.SynchronizeComplete when loadingDestination == LoadingDestination.Synchronizing:
                    if (SceneManager.GetActiveScene().name == game.gameScene)
                    {
                        ShowSceneLoading(LoadingDestination.Match);
                        localMatchLoaded = true;
                        RefreshMatchLoading();
                    }
                    else
                    {
                        HideSceneLoading();
                    }
                    break;
            }
        }

        internal void RefreshMatchLoading()
        {
            if (loadingDestination != LoadingDestination.Match) return;
            // A rolled-back or failed deploy clears the stage without loading the match scene.
            if (game.MatchLoading == MatchLoadingStage.Hidden
                && game.State is SessionState.Lobby or SessionState.Failed or SessionState.Offline or SessionState.ShuttingDown)
            {
                HideSceneLoading();
                return;
            }
            if (loadingScreen != null)
                loadingScreen.SetStatus(game.MatchLoading == MatchLoadingStage.WaitingForSquad
                    ? LoadingScreen.WaitingForSquadStatus : LoadingScreen.LoadingStatus);
            BindLoadingMatchState(NetworkMatchStateManager.Instance);
            // The stage clears when the Insertion camera, or the gameplay camera, is presented.
            if (localMatchLoaded && game.MatchLoading == MatchLoadingStage.Hidden
                && loadingMatchState != null && loadingMatchState.IsSpawned
                && loadingMatchState.State is NetworkMatchState.Playing or NetworkMatchState.GameOver)
                HideSceneLoading();
        }

        private void BindLoadingMatchState(NetworkMatchStateManager state)
        {
            if (ReferenceEquals(loadingMatchState, state)) return;
            if (loadingMatchState != null) loadingMatchState.OnStateChanged -= OnLoadingMatchStateChanged;
            loadingMatchState = state;
            if (loadingMatchState != null) loadingMatchState.OnStateChanged += OnLoadingMatchStateChanged;
        }

        private void OnLoadingMatchStateChanged(NetworkMatchState before, NetworkMatchState after) => RefreshMatchLoading();

        internal bool NeedsMenuLoad => !string.IsNullOrEmpty(game.mainMenuScene) && SceneManager.GetActiveScene().name != game.mainMenuScene;

        internal void BeginMenuLoading()
        {
            if (!NeedsMenuLoad) return;
            UiStateStack.LeaveGameplay();
            ShowSceneLoading(LoadingDestination.Menu);
        }
    }
}
