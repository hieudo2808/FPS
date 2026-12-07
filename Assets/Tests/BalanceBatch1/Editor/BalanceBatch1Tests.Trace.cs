using System;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class BalanceBatch1Tests
    {
        private static readonly DateTime TraceUtc = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        [Test]
        public void TraceRow_UsesInvariantDecimalsAndQuotesText()
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");
                string row = BalanceTrace.Row(TraceUtc, "run", CampaignChapter.Factory, 2, "tank_end", 42,
                    0.125f, null, 12.5, "encounter", "Tank, \"cold storage\"");

                Assert.That(row, Is.EqualTo(
                    "2026-12-07T12:00:00.0000000Z,run,Factory,2,tank_end,42,0.125,,12.5,encounter,\"Tank, \"\"cold storage\"\"\""));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Test]
        public void TraceRow_HasSameColumnCountAsHeader()
        {
            string row = BalanceTrace.Row(TraceUtc, "run", CampaignChapter.Factory, 1, "implant", 42, 35f, 0f, 35f);

            Assert.That(BalanceTrace.Header.Split(','), Has.Length.EqualTo(11));
            Assert.That(row.Split(','), Has.Length.EqualTo(BalanceTrace.Header.Split(',').Length));
        }

        [TestCase(0f, false)]
        [TestCase(44f, false)]
        [TestCase(46f, true)]
        [TestCase(180f, true)]
        public void OutsideView_UsesHorizontalNinetyDegreeCone(float angle, bool expected)
        {
            Vector3 victim = new(4f, 1f, -3f);
            Vector3 source = victim + Quaternion.Euler(0f, angle, 0f) * Vector3.forward + Vector3.up * 10f;

            Assert.That(BalanceTrace.IsOutsideView(victim, Vector3.forward + Vector3.up, source), Is.EqualTo(expected));
        }

        [Test]
        public void OutsideView_ZeroHorizontalDirectionIsInside()
        {
            Assert.That(BalanceTrace.IsOutsideView(Vector3.zero, Vector3.forward, Vector3.up), Is.False);
            Assert.That(BalanceTrace.IsOutsideView(Vector3.zero, Vector3.zero, Vector3.back), Is.False);
        }
    }
}
