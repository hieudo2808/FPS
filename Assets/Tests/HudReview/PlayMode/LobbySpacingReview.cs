#if UNITY_EDITOR
using System.Collections;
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
using TMPro;
namespace FPS.Tests {
public class LobbySpacingReview {
 [UnityTest] public IEnumerator CheckLobby(){
  yield return SceneManager.LoadSceneAsync("MainMenu");yield return null;
  var net=NetworkManager.Singleton;net.NetworkConfig.ConnectionApproval=false;net.NetworkConfig.PlayerPrefab=null;
  ushort port;using(var udp=new UdpClient(0))port=(ushort)((IPEndPoint)udp.Client.LocalEndPoint).Port;
  net.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",port,"127.0.0.1");Assert.IsTrue(net.StartHost());
  var session=NetworkGameManager.Instance;
  typeof(LobbyReturn).GetMethod("EnterReturnedLobby",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(session.LobbyReturn,null);
  typeof(NetworkGameManager).GetProperty("CurrentJoinCode").SetValue(session,"B7N4QK");
  net.SceneManager.LoadScene("LobbyScene",LoadSceneMode.Single);
  for(int i=0;i<600 && (WaitingRoomManager.Instance==null || !WaitingRoomManager.Instance.IsSpawned);i++)yield return null;
  var room=WaitingRoomManager.Instance;Assert.IsTrue(room.IsSpawned);yield return new WaitForSecondsRealtime(1.1f);
  foreach(string id in new[]{"StartingMapDropdown","CharacterDropdown","DifficultyDropdown"}){
   var drop=GameObject.Find(id).GetComponent<TMP_Dropdown>();Assert.IsTrue(drop.interactable);
   var arrow=(RectTransform)drop.transform.Find("Arrow");Assert.AreEqual(0,arrow.anchoredPosition.y);
   drop.Show();yield return new WaitForSecondsRealtime(.35f);
   var opts=drop.GetComponentsInChildren<Toggle>();Assert.GreaterOrEqual(opts.Length,3);opts[id=="CharacterDropdown"?1:2].isOn=true;yield return new WaitForSecondsRealtime(.4f);
  }
  Assert.AreEqual(CampaignChapter.Laboratory,room.StartingChapter.Value);Assert.AreEqual(2,(int)room.LobbyDifficulty.Value);
  var tier=room.LobbyDifficulty.Value;room.LobbyDifficulty.Value=DifficultyLevel.Pandemonium;yield return new WaitForSecondsRealtime(.2f);room.LobbyDifficulty.Value=tier;GameObject.Find("ReadyBtn").GetComponent<Button>().onClick.Invoke();yield return new WaitForSecondsRealtime(.45f);Assert.IsTrue(room.AreAllPlayersReady());
  for(int i=1;i<4;i++)room.Players.Add(new PlayerLobbyData{clientId=(ulong)i,playerName=new Unity.Collections.FixedString64Bytes(new[]{"","Minh Anh","Nguyễn Hoàng Phương","Kai"}[i]),isReady=i!=2,characterId=(byte)new[]{PlayerCharacterId.Clove,PlayerCharacterId.Brimstone,PlayerCharacterId.Sage,PlayerCharacterId.Gekko}[i]});
  yield return new WaitForSecondsRealtime(.6f);var list=(RectTransform)GameObject.Find("PlayerList").transform;Assert.AreEqual(4,list.childCount);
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
