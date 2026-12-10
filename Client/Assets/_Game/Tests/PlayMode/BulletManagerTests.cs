using Leidian.Battle;
using NUnit.Framework;
using UnityEngine;

namespace Leidian.Tests.PlayMode
{
    public sealed class BulletManagerTests
    {
        [Test]
        public void ExpiringAnEarlierShotPreservesTheSurvivorsCollisionIndex()
        {
            var root = new GameObject("Test bullets");
            try
            {
                var manager = root.AddComponent<BulletManager>();
                manager.Spawn(BulletFaction.Enemy, Vector2.zero, Vector2.zero, .2f, 1f, lifetime: .01f);
                var survivor = manager.Spawn(BulletFaction.Player, Vector2.one, Vector2.zero, .2f, 1f);
                manager.Tick(.02f, Rect.MinMaxRect(-5f, -10f, 5f, 10f));

                Assert.AreEqual(1, manager.ActiveBulletCount);
                BulletData hit = null;
                manager.ResolveHitsAgainstCircle(BulletFaction.Player, 1f, 1f, .2f, bullet => hit = bullet);
                Assert.AreSame(survivor, hit);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
