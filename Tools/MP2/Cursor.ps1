# Test the actual menu stack against a deterministic cursor. No Editor or OS input.
$ErrorActionPreference='Stop'
$f="$PSScriptRoot/../../Assets/FPS/Features"
$stack=Get-Content "$f/UI/Runtime/UiStateStack.cs" -Raw
$menu=Get-Content "$f/UI/Runtime/InGameMenuUI.cs"
$code=@"
$stack
namespace UnityEngine {
    public class GameObject {
        public Transform transform=new();
        public bool activeInHierarchy=true;
        public void SetActive(bool state)=>activeInHierarchy=state;
        public T GetComponent<T>() where T:class=>null;
        public T AddComponent<T>() where T:new()=>new();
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
    public class NetworkGameManager {
        public static NetworkGameManager Instance=new();
        public void Disconnect(){}
    }
    public class Trial {
        $([regex]::Match(($menu -join [Environment]::NewLine),'(?s)public void LeaveMatch\(\).*?\n        }').Value)
        public string Pointers(CursorLockMode start){
            Cursor.lockState=start;
            UiStateStack.Push(UiScreen.Pause,new(),null);
            UiStateStack.Push(UiScreen.ConfirmLeave,new(),null);
            string s=$"C# | start={start} confirm={Cursor.lockState}";
            LeaveMatch();
            s+=$" leave={Cursor.lockState}";
            UiStateStack.Clear(); // OnSceneChanged, dòng 45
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
