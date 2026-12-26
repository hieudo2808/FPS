# Test the actual menu stack against a deterministic cursor. No Editor or OS input.
$ErrorActionPreference='Stop'
$f="$PSScriptRoot/../../Assets/FPS/Features"
$stack=Get-Content "$f/UI/Runtime/UiStateStack.cs" -Raw
$menu=Get-Content "$f/UI/Runtime/InGameMenuUI.cs" -Raw
$exit=Get-Content "$f/Networking/Runtime/SessionExit.cs" -Raw
$overlay=Get-Content "$f/Networking/Runtime/SceneLoadingOverlay.cs" -Raw
function Read-Code([string]$source,[string]$pattern) {
    $found=[regex]::Match($source,"(?s)$pattern")
    if(!$found.Success){throw "Not found: $pattern"}
    $found.Value
}
# Leaving frees the cursor inside Disconnect, so compile the real path up to that call. It must come before the first await.
$leave=(Read-Code $exit '(?<=async Task DisconnectAsync\(\)\s*\{)((?!await).)*?BeginMenuLoading\(\);')
$code=@"
$stack
namespace UnityEngine {
    public class GameObject {
        public Transform transform=new();
        public bool activeInHierarchy=true;
        public void SetActive(bool state)=>activeInHierarchy=state;
        public T GetComponent<T>() where T:new()=>new();
        public T[] GetComponentsInChildren<T>()=>Array.Empty<T>();
    }
    public class Transform { public bool IsChildOf(Transform t)=>false; }
    public class CanvasGroup { public bool interactable,blocksRaycasts; public float alpha; }
    public enum CursorLockMode { None,Locked }
    public static class Cursor { public static bool visible=true; public static CursorLockMode lockState; }
    public static class Debug { public static void LogWarning(string s)=>throw new Exception(s); }
    public static class Time { public static int frameCount; }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute:Attribute {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){}
    }
}
namespace UnityEngine.EventSystems {
    public class EventSystem {
        public static EventSystem current=new();
        public GameObject currentSelectedGameObject;
        public void SetSelectedGameObject(GameObject o)=>currentSelectedGameObject=o;
    }
}
namespace UnityEngine.SceneManagement {
    public struct Scene {}
    public static class SceneManager { public static Action<Scene,Scene> activeSceneChanged; }
}
namespace UnityEngine.UI {
    public class Selectable {public bool IsInteractable()=>false; public GameObject gameObject; }
}
namespace FPS {
    public static class InputManager { public static bool GameplayInputBlocked; }
    public enum SessionState { InMatch,ShuttingDown }
    public class SceneLoadingOverlay {
        enum LoadingDestination { Menu }
        bool NeedsMenuLoad=>true;
        void ShowSceneLoading(LoadingDestination d){}
        $(Read-Code $overlay 'internal void BeginMenuLoading\(\).*?\n        }')
    }
    public class NetworkGameManager {
        public static NetworkGameManager Instance=new();
        public SessionState State;
        public bool intentionalShutdown;
        public SceneLoadingOverlay LoadingOverlay=new();
        public string pendingMenuNotice;
        NetworkGameManager game=>this;
        public void Disconnect(){
            $leave
        }
    }
    public class Trial {
        $(Read-Code $menu 'private static void ClearUiSelection\(\).*?\n        }')
        $(Read-Code $menu 'public void LeaveMatch\(\).*?\n        }')
        public string Pointers(CursorLockMode start){
            Cursor.lockState=start;
            UiStateStack.Push(UiScreen.Pause,new(),null);
            UiStateStack.Push(UiScreen.ConfirmLeave,new(),null);
            string s=$"C# | start={start} confirm={Cursor.lockState}";
            LeaveMatch();
            s+=$" leave={Cursor.lockState}";
            UiStateStack.Clear(); // OnSceneChanged
            return s+$" scene={Cursor.lockState}";
        }
    }
}
"@
Add-Type -TypeDefinition ($code.Replace('namespace FPS','namespace CursorProbe'))
$probe=[CursorProbe.Trial]::new()
$result=@($probe.Pointers('Locked');$probe.Pointers('None'))
$result
if($result -notmatch 'confirm=None leave=None scene=None'){exit 1}
