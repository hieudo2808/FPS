using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        [TestCase(typeof(CampaignMissionController), "FeedbackRpc", SendTo.ClientsAndHost, RpcInvokePermission.Server)]
        [TestCase(typeof(CampaignMissionController), "SupplyFeedbackRpc", SendTo.ClientsAndHost, RpcInvokePermission.Server)]
        [TestCase(typeof(WaitingRoomManager), nameof(WaitingRoomManager.SetCharacterServerRpc), SendTo.Server, RpcInvokePermission.Everyone)]
        [TestCase(typeof(WaitingRoomManager), nameof(WaitingRoomManager.ToggleReadyServerRpc), SendTo.Server, RpcInvokePermission.Everyone)]
        [TestCase(typeof(WaitingRoomManager), nameof(WaitingRoomManager.SetDifficultyServerRpc), SendTo.Server, RpcInvokePermission.Everyone)]
        public void SessionRpc_HasExpectedMetadata(Type type, string methodName, SendTo target, RpcInvokePermission permission)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var method = type.GetMethod(methodName, flags);
            Assert.That(method, Is.Not.Null, methodName);

            var rpc = method.GetCustomAttributesData().SingleOrDefault(attribute => attribute.AttributeType == typeof(RpcAttribute));
            Assert.That(rpc, Is.Not.Null, methodName);
            Assert.That(Convert.ToInt32(rpc.ConstructorArguments[0].Value), Is.EqualTo((int)target));

            var invokePermission = rpc.NamedArguments.SingleOrDefault(argument => argument.MemberName == nameof(RpcAttribute.InvokePermission));
            Assert.That(invokePermission.MemberInfo, Is.Not.Null, $"{methodName} must declare InvokePermission.");
            Assert.That(Convert.ToInt32(invokePermission.TypedValue.Value), Is.EqualTo((int)permission));
        }
    }
}
