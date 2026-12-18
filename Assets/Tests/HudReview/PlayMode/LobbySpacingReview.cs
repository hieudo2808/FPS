#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
namespace FPS.Tests {
public class LobbySpacingReview {
 const string Root=".udk-probe/lobby-spacing/";
 [MenuItem("Tools/Align Lobby Controls Once")]
 static void Align(){
  string path="Assets/FPS/Scenes/LobbyScene.unity";
  if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetSceneByPath(path).isLoaded)throw new System.InvalidOperationException();
  var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
  try{
   var shell=scene.GetRootGameObjects().Single(o=>o.name=="Canvas").transform.Find("LobbyShell");
   RectTransform R(string name)=>(RectTransform)shell.Find(name);
   foreach(var name in new[]{"MissionPanel/DifficultyDropdown","MissionPanel/CharacterDropdown"}){
    R(name+"/Arrow").anchoredPosition=new Vector2(-16,0);
    var mark=R(name).GetComponentsInChildren<RectTransform>(true).Single(a=>a.name=="Item Checkmark");mark.sizeDelta=new Vector2(16,16);mark.anchoredPosition=new Vector2(8,0);
   }
   foreach(var name in new[]{"LobbyHeader/CopyCodeBtn","MissionPanel/StartGameBtn","MissionPanel/ReadyBtn"}){
    var label=R(name+"/Text");label.anchoredPosition=Vector2.zero;label.sizeDelta=new Vector2(name.EndsWith("ReadyBtn")?-54:-12,0);label.GetComponent<TMP_Text>().horizontalAlignment=HorizontalAlignmentOptions.Center;
   }
   R("LobbyHeader/CopyCodeBtn").anchoredPosition=new Vector2(823,-32);
   R("LobbyHeader/RoomCodeLabel").anchoredPosition=new Vector2(516,-34);
   R("MissionPanel/Description").anchoredPosition=new Vector2(0,-226);
   R("MissionPanel/DifficultyDescription").anchoredPosition=new Vector2(0,-194);
   R("MissionPanel/SessionHeading").anchoredPosition=new Vector2(0,2);
   EditorSceneManager.MarkSceneDirty(scene);Assert.IsTrue(EditorSceneManager.SaveScene(scene));
  } finally { EditorSceneManager.CloseScene(scene,true); }
  var asset="Assets/FPS/Features/UI/Content/Prefabs/PlayerEntry_Tactical.prefab";var go=PrefabUtility.LoadPrefabContents(asset);
  try{
   RectTransform R(string name)=>(RectTransform)go.transform.Find(name);
   R("OperatorName").anchoredPosition=new Vector2(18,-5);R("OperatorName").sizeDelta=new Vector2(-150,28);
   R("OperatorDetail").anchoredPosition=new Vector2(18,-23);R("OperatorDetail").sizeDelta=new Vector2(-150,28);
   R("Readiness").anchoredPosition=new Vector2(-18,-5);
   Assert.IsNotNull(PrefabUtility.SaveAsPrefabAsset(go,asset));
  } finally {PrefabUtility.UnloadPrefabContents(go);}
 }
 static IEnumerator Snap(string name){yield return new WaitForEndOfFrame();var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Root+name+".png",t.EncodeToPNG()); Object.Destroy(t);}
 [UnityTest] public IEnumerator CheckLobby(){
  yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;
  var net=NetworkManager.Singleton;net.NetworkConfig.ConnectionApproval=false;net.NetworkConfig.PlayerPrefab=null;
  ushort port;using(var udp=new UdpClient(0))port=(ushort)((IPEndPoint)udp.Client.LocalEndPoint).Port;
  net.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",port,"127.0.0.1");Assert.IsTrue(net.StartHost());
  var session=NetworkGameManager.Instance;
  typeof(NetworkGameManager).GetMethod("EnterReturnedLobby",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(session,null);
  typeof(NetworkGameManager).GetProperty("CurrentJoinCode").SetValue(session,"B7N4QK");
  net.SceneManager.LoadScene("LobbyScene",LoadSceneMode.Single);
  for(int i=0;i<600 && (WaitingRoomManager.Instance==null || !WaitingRoomManager.Instance.IsSpawned);i++)yield return null;
  var room=WaitingRoomManager.Instance;Assert.IsTrue(room.IsSpawned);yield return new WaitForSecondsRealtime(1.1f);
  foreach(string id in new[]{"StartingMapDropdown","CharacterDropdown","DifficultyDropdown"}){
   var drop=GameObject.Find(id).GetComponent<TMP_Dropdown>();Assert.IsTrue(drop.interactable);
   var arrow=(RectTransform)drop.transform.Find("Arrow");Assert.AreEqual(0,arrow.anchoredPosition.y);
   drop.Show();yield return new WaitForSecondsRealtime(.35f);yield return Snap(id);
   var opts=drop.GetComponentsInChildren<Toggle>();Assert.GreaterOrEqual(opts.Length,3);opts[id=="CharacterDropdown"?1:2].isOn=true;yield return new WaitForSecondsRealtime(.4f);
  }
  Assert.AreEqual(CampaignChapter.Laboratory,room.StartingChapter.Value);Assert.AreEqual(2,(int)room.LobbyDifficulty.Value);
  yield return Snap("selected");GameObject.Find("ReadyBtn").GetComponent<Button>().onClick.Invoke();yield return new WaitForSecondsRealtime(.45f);Assert.IsTrue(room.AreAllPlayersReady());yield return Snap("ready");
  for(int i=1;i<4;i++)room.Players.Add(new PlayerLobbyData{clientId=(ulong)i,playerName=new Unity.Collections.FixedString64Bytes(new[]{"","Minh Anh","Nguyễn Hoàng Phương","Kai"}[i]),isReady=i!=2,characterId=(byte)new[]{PlayerCharacterId.Clove,PlayerCharacterId.Brimstone,PlayerCharacterId.Sage,PlayerCharacterId.Gekko}[i]});
  yield return new WaitForSecondsRealtime(.6f);yield return Snap("full");var list=(RectTransform)GameObject.Find("PlayerList").transform;Assert.AreEqual(4,list.childCount);
  foreach(RectTransform row in list){Assert.GreaterOrEqual(row.rect.height,54);Assert.GreaterOrEqual(((RectTransform)row.Find("OperatorName")).offsetMin.x,16);Assert.IsFalse(row.Find("OperatorName").GetComponent<TMP_Text>().isTextOverflowing);}
  var last=list.GetChild(3);
  room.Players.RemoveAt(3);yield return new WaitForSecondsRealtime(.35f);
  Assert.AreSame(last,list.GetChild(3));Assert.IsTrue(last.Find("OpenSlot").gameObject.activeSelf);Assert.AreEqual(38,((RectTransform)last).rect.height);
  Assert.IsFalse(last.Find("OperatorName").gameObject.activeSelf);
  var ui=Object.FindAnyObjectByType<WaitingRoomUI>();
  typeof(WaitingRoomUI).GetMethod("OpenLeaveConfirm",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui,new object[]{2});
  Assert.IsTrue(Object.FindAnyObjectByType<ConfirmDialogView>().IsOpen);
  net.Shutdown();yield return null;
 }
}}
#endif
