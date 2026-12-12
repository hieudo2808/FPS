using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS
{
    public partial class NetworkGameManager
    {
        private enum LoadingDestination { None, Lobby, Match, Synchronizing, Menu }

        [Header("Loading UI")]
        [SerializeField] private GameObject loadingScreenPrefab;

        private LoadingScreen loadingScreen;
        private LoadingDestination loadingDestination;
        private NetworkSceneManager loadingSceneManager;
        private NetworkMatchStateManager loadingMatchState;
        private bool localMatchLoaded;
        private Task returnToMenuTask;

        private void ShowSceneLoading(LoadingDestination destination)
        {
            if (loadingDestination != destination)
            {
                localMatchLoaded = false;
                loadingDestination = destination;
            }
            if (loadingScreen == null && loadingScreenPrefab != null)
                loadingScreen = Instantiate(loadingScreenPrefab, transform).GetComponent<LoadingScreen>();
            if (loadingScreen != null) loadingScreen.Show();
        }

        private void HideSceneLoading()
        {
            loadingDestination = LoadingDestination.None;
            localMatchLoaded = false;
            BindLoadingMatchState(null);
            if (loadingScreen != null) loadingScreen.Hide();
        }

        private void BindLoadingSceneEvents()
        {
            var sceneManager = NetworkManager.Singleton?.SceneManager;
            if (sceneManager == loadingSceneManager) return;
            UnbindLoadingSceneEvents();
            loadingSceneManager = sceneManager;
            if (loadingSceneManager != null)
                loadingSceneManager.OnSceneEvent += HandleLoadingSceneEvent;
        }

        private void UnbindLoadingSceneEvents()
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
                case SceneEventType.Load when sceneEvent.SceneName == lobbyScene:
                    ShowSceneLoading(LoadingDestination.Lobby);
                    break;
                case SceneEventType.Load when sceneEvent.SceneName == gameScene:
                    ShowSceneLoading(LoadingDestination.Match);
                    RefreshMatchLoading();
                    break;
                case SceneEventType.LoadComplete when sceneEvent.SceneName == lobbyScene && loadingDestination == LoadingDestination.Lobby:
                    HideSceneLoading();
                    break;
                case SceneEventType.LoadComplete when sceneEvent.SceneName == gameScene && loadingDestination == LoadingDestination.Match:
                    localMatchLoaded = true;
                    RefreshMatchLoading();
                    break;
                case SceneEventType.SynchronizeComplete when loadingDestination == LoadingDestination.Synchronizing:
                    if (SceneManager.GetActiveScene().name == gameScene)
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

        private void RefreshMatchLoading()
        {
            if (loadingDestination != LoadingDestination.Match) return;
            // A rolled-back or failed deploy clears the stage without loading the match scene.
            if (MatchLoading == MatchLoadingStage.Hidden
                && State is SessionState.Lobby or SessionState.Failed or SessionState.Offline or SessionState.ShuttingDown)
            {
                HideSceneLoading();
                return;
            }
            if (loadingScreen != null)
                loadingScreen.SetStatus(MatchLoading == MatchLoadingStage.WaitingForSquad
                    ? LoadingScreen.WaitingForSquadStatus : LoadingScreen.LoadingStatus);
            BindLoadingMatchState(NetworkMatchStateManager.Instance);
            // The stage clears when the Insertion camera, or the gameplay camera, is presented.
            if (localMatchLoaded && MatchLoading == MatchLoadingStage.Hidden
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

        private bool NeedsMenuLoad => !string.IsNullOrEmpty(mainMenuScene) && SceneManager.GetActiveScene().name != mainMenuScene;

        private void BeginMenuLoading()
        {
            if (!NeedsMenuLoad) return;
            UiStateStack.LeaveGameplay();
            ShowSceneLoading(LoadingDestination.Menu);
        }

        private async Task ReturnToMenuCoreAsync(bool clearReconnectCredentials)
        {
            BeginMenuLoading();
            try
            {
                await CleanupTransportAsync(clearReconnectCredentials);
                sessionCoordinator.CancelActive(SessionState.Offline);
                if (!NeedsMenuLoad) return;

                await Awaitable.NextFrameAsync();
                if (Application.CanStreamedLevelBeLoaded(mainMenuScene))
                    await SceneManager.LoadSceneAsync(mainMenuScene);
                else
                    OnConnectionFailed?.Invoke($"Could not load scene {mainMenuScene}.");
            }
            finally
            {
                HideSceneLoading();
            }
        }
    }
}
