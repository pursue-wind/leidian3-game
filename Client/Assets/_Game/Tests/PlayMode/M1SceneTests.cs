using System.Collections;
using System.IO;
using Leidian.Battle;
using Leidian.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Leidian.Tests.PlayMode
{
    public sealed class M1SceneTests
    {
        BattleController battle;
        RailMission rail;
        FlightDeck deck;
        FlightStick stick;
        RailLockPad pad;
        PointerEventData left,right;
        static string Output
        {
            get {
                var args=System.Environment.GetCommandLineArgs();
                int i=System.Array.IndexOf(args,"-flightCaptureDir");
                return i>=0 && i+1<args.Length?args[i+1]:null;
            }
        }

        IEnumerator Launch()
        {
            yield return SceneManager.LoadSceneAsync("Battle_M1",LoadSceneMode.Single);
            yield return null;
            battle=Object.FindObjectOfType<BattleController>();rail=battle.rail;deck=Object.FindObjectOfType<FlightDeck>();
            Assert.AreEqual(BattleState.Ready,battle.CurrentState);
            deck.launch.onClick.Invoke();
            yield return null;
            stick=Object.FindObjectOfType<FlightStick>();pad=Object.FindObjectOfType<RailLockPad>();
            left=new PointerEventData(EventSystem.current){pointerId=3,position=new Vector2(80,80)};
            right=new PointerEventData(EventSystem.current){pointerId=7,position=new Vector2(Screen.width-150,60)};
            Assert.IsFalse(rail.flightCamera.orthographic);
            Assert.GreaterOrEqual(rail.Targets.Count,8,"Opening wave should launch dense mixed formation");
            Assert.IsTrue(deck.instruments.activeInHierarchy);
        }

        void Steer(Vector2 direction)
        {
            left.position=new Vector2(80,80)+direction*Mathf.Max(32f,Mathf.Min(Screen.width,Screen.height)*.10f);
            ExecuteEvents.Execute(stick.gameObject,left,ExecuteEvents.dragHandler);
        }
        void PressStick(){ExecuteEvents.Execute(stick.gameObject,left,ExecuteEvents.pointerDownHandler);}
        void Scan(){ExecuteEvents.Execute(pad.gameObject,right,ExecuteEvents.pointerDownHandler);}
        void Fire(){ExecuteEvents.Execute(pad.gameObject,right,ExecuteEvents.pointerUpHandler);}

        [UnityTest]
        public IEnumerator DualTouchVolleyPauseAndRestart()
        {
            yield return Launch();PressStick();Scan();
            for(int i=0;i<18;i++){Steer(new Vector2(.14f,0));battle.AdvanceSimulation(1f/30);}
            Assert.That(rail.Locks.Count,Is.InRange(3,rail.MaxLocks));
            yield return null;
            Canvas.ForceUpdateCanvases();
            var sight=Object.FindObjectOfType<RailSight>();
            var mesh=sight.canvasRenderer.GetMesh();
            Assert.IsNotNull(mesh,"Lock HUD generated a canvas mesh");
            Assert.Greater(mesh.vertexCount,100,"Scan ring and target brackets rendered");
            Assert.IsTrue(mesh.bounds.Intersects(new Bounds(sight.rectTransform.rect.center,sight.rectTransform.rect.size)),"Reticle is on screen");
            Assert.Greater(rail.Offset.x,0);
            var wrong=new PointerEventData(EventSystem.current){pointerId=99};
            ExecuteEvents.Execute(pad.gameObject,wrong,ExecuteEvents.pointerUpHandler);
            Assert.IsTrue(rail.Scanning);
            Fire();
            for(int i=0;i<75;i++)battle.AdvanceSimulation(1f/30);
            Assert.That(rail.weapons.MissilesFired,Is.InRange(3,rail.MaxLocks));
            Assert.GreaterOrEqual(rail.weapons.MissileHits,3);
            Scan();
            battle.SendMessage("OnApplicationPause",true);
            float clock=rail.Clock;var camera=rail.flightCamera.transform.position;
            battle.AdvanceSimulation(1);Assert.AreEqual(clock,rail.Clock);Assert.AreEqual(camera,rail.flightCamera.transform.position);
            Assert.IsFalse(rail.Scanning);
            deck.PrimaryAction();Assert.IsFalse(battle.IsPaused);
            int charges=rail.Pilot.DodgeCharges;
            Assert.IsTrue(rail.Pilot.TryDodge());Assert.AreEqual(charges-1,rail.Pilot.DodgeCharges);
            for(int i=0;i<20;i++)battle.AdvanceSimulation(1f/30);
            int finished=0;battle.OnBattleFinished+=s=>finished++;
            rail.Pilot.TakeDamage(rail.Pilot.CurrentHp+rail.Pilot.CurrentShield+1,Leidian.Numeric.ElementType.Fire,null);
            Assert.AreEqual(BattleState.Defeat,battle.CurrentState);Assert.AreEqual(1,finished);
            deck.PrimaryAction();Assert.AreEqual(BattleState.Fighting,battle.CurrentState);
            Assert.GreaterOrEqual(rail.Targets.Count,8); Assert.AreEqual(0,rail.weapons.LiveCount);
            Assert.AreEqual(0,rail.PeakLocks);Assert.AreEqual(0,rail.Clock);
        }

        [UnityTest]
        public IEnumerator FlightArtThrottleAndClimaxVolley()
        {
            yield return Launch();
            var hull = rail.airframe.GetComponent<MeshFilter>().sharedMesh;
            Assert.LessOrEqual(hull.triangles.Length / 3, 3000);
            Assert.Greater(hull.bounds.max.z, 4f, "The scene must use the long-nosed display fighter mesh");
            Assert.AreEqual("Leidian/Coastal Airspace", rail.courseSky.sharedMaterial.shader.name);
            Assert.IsTrue(rail.courseSky.sharedMaterial.shader.isSupported);
            Assert.AreEqual(3, rail.tunnelBeams.Length);
            Assert.AreEqual(4, rail.tunnelBeams[2].GetComponentsInChildren<BoxCollider>(true).Length);

            deck.throttleButton.onClick.Invoke();
            for (int i=0; i<16; i++) battle.AdvanceSimulation(1f/30f);
            Assert.AreEqual(1f, rail.Throttle);
            float boostedLength = rail.jetPlumes[0].localScale.y;
            deck.throttleButton.onClick.Invoke();
            for (int i=0; i<24; i++) battle.AdvanceSimulation(1f/30f);
            Assert.AreEqual(-1f, rail.Throttle);
            Assert.Less(rail.jetPlumes[0].localScale.y, boostedLength*.4f);
            var jet=rail.jetPlumes[0];
            Vector3 nozzle=rail.airframe.InverseTransformPoint(jet.TransformPoint(Vector3.up*.5f));
            Assert.Less(Vector3.Distance(nozzle,new Vector3(-.83f,0,-2.76f)),.001f);

            rail.Pilot.AddUltimateCharge(100f);
            Assert.IsTrue(rail.Pilot.TryActivateUltimate());
            Assert.IsTrue(rail.Scanning);
            for (int i=0; i<8; i++) battle.AdvanceSimulation(1f/30f);
            Assert.Greater(rail.Locks.Count,0);
            rail.ReleaseLock();
            for (int i=0; i<12; i++) battle.AdvanceSimulation(1f/30f);
            Assert.Greater(rail.weapons.MissilesFired,0);
            Assert.Greater(rail.weapons.vapour.particleCount,0);
            battle.SetPaused(true);
            Assert.IsTrue(rail.weapons.vapour.isPaused);
            battle.SetPaused(false);
            rail.weapons.Clear();
            Assert.AreEqual(0,rail.weapons.vapour.particleCount);
        }

        [UnityTest]
        public IEnumerator FlyCourseDestroyBothNodesAndCore()
        {
            yield return Launch();
            int finished=0;bool shielded=false; battle.OnBattleFinished+=s=>finished++;
            for(int frame=0;frame<30*165 && !battle.IsPaused;frame++){
                float t=rail.Clock;Vector2 want=new Vector2(Mathf.Sin(t*.81f)*15f,Mathf.Sin(t*.66f)*5f);
                if(rail.Phase==3){
                    RailTarget target=null;
                    foreach(var a in rail.Targets) if(a.Alive && a.Vulnerable && a.IsBossPart){target=a;break;}
                    if(rail.Core && !rail.Core.Vulnerable && rail.BossShieldActive)shielded=true;
                    if(target){
                        var local=rail.Pilot.transform.InverseTransformPoint(target.transform.position);
                        float z=Mathf.Max(1,local.z);
                        want=new Vector2((local.x+rail.Offset.x)/(1+1.5f*z/110f),(local.y+rail.Offset.y)/(1+1.65f*z/110f));
                    }
                }
                rail.Pilot.SetMoveInput(Vector2.ClampMagnitude((want-rail.Offset)*.40f,1));
                if(frame%48==0)rail.HoldLock();if(frame%48==32)rail.ReleaseLock();
                if(rail.weapons.NearestThreat && (rail.weapons.NearestThreat.position-rail.Pilot.transform.position).sqrMagnitude<220)
                    rail.Pilot.TryDodge();
                if(rail.Pilot.UltimateGauge>=100)rail.Pilot.TryActivateUltimate();
                battle.AdvanceSimulation(1f/30);
                if(frame%240==239)yield return null;
            }
            Assert.AreEqual(BattleState.Victory,battle.CurrentState,"mission clock "+rail.Clock+" HP "+rail.Pilot.CurrentHp+" livingNodes "+rail.LivingNodes);
            Assert.IsTrue(shielded);Assert.AreEqual(3,rail.BridgesPassed);Assert.Greater(rail.Flybys,0);
            Assert.GreaterOrEqual(battle.LastSummary.KillCount,25,"Dense arcade waves should yield high kill count");
            Assert.AreEqual(1,finished);Assert.IsTrue(battle.LastSummary.Victory);
            Assert.That(battle.LastSummary.DurationSec,Is.InRange(95f,165f));
            Debug.LogFormat("Rail acceptance: victory {0:F1}s, kills {1}, maxCombo {2}, flybys {3}, gates {4}",rail.Clock,battle.LastSummary.KillCount,rail.MaxCombo,rail.Flybys,rail.BridgesPassed);
            deck.PrimaryAction();Assert.AreEqual(0,rail.Phase);Assert.IsFalse(rail.bossHull.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator ChainLightningFourTargetConduction()
        {
            yield return Launch();
            Assert.IsTrue(rail.LightningReady);
            Assert.IsNotNull(deck.lightningButton,"Chain Lightning skill button exists");
            Assert.IsNotNull(stick.stickBase,"Virtual joystick base exists");
            deck.lightningButton.onClick.Invoke();
            Assert.IsTrue(rail.LightningSelecting,"Clicking lightning button enters 4-target selection mode");

            int picked=0;
            for(int i=0;i<rail.Targets.Count && picked<4;i++)
            {
                var t=rail.Targets[i];
                if(!t || !t.Alive || !t.Vulnerable) continue;
                Vector3 sp=rail.flightCamera.WorldToScreenPoint(t.transform.position);
                if(sp.z<6f) continue;
                if(rail.TryPickLightningAtScreenPoint(new Vector2(sp.x,sp.y),false)) picked++;
            }
            Assert.AreEqual(4,picked,"Picked 4 targets by clicking them on screen");
            Assert.IsFalse(rail.LightningSelecting,"4th target auto-triggers Chain Lightning");
            Assert.AreEqual(1,rail.LightningCasts);

            for(int f=0;f<24;f++) battle.AdvanceSimulation(1f/30f);
            Assert.GreaterOrEqual(rail.weapons.LightningStrikes,4,"Lightning conducted sequentially across all 4 targets");
            Assert.Greater(rail.LightningCooldown,0f,"Skill entered cooldown after casting");
            Debug.LogFormat("Chain Lightning verified: strikes {0}, kills {1}, combo {2}",rail.weapons.LightningStrikes,battle.LastSummary.KillCount,rail.Combo);
        }

        [UnityTest]
        public IEnumerator RecordOpeningFlight()
        {
            if(Output==null){Assert.Ignore("Capture enabled with -flightCaptureDir");yield break;}
            yield return Launch();Directory.CreateDirectory(Output);
            var frames=Path.Combine(Output,"RaidFrames");Directory.CreateDirectory(frames);
            Camera cam=rail.flightCamera;var original=cam.targetTexture;
            var rt=RenderTexture.GetTemporary(1280,720,24);
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            var mix=new float[22050*20];int n=0;int oldRate=Time.captureFramerate;
            System.Action<AudioClip,float> record=(clip,volume)=>{
                var samples=new float[clip.samples];clip.GetData(samples,0);
                int start=(int)(n*22050L/24);
                for(int i=0;i<samples.Length && start+i<mix.Length;i++)mix[start+i]+=samples[i]*volume;
            };
            try{
                cam.targetTexture=rt;Time.captureFramerate=24;rail.SoundPlayed+=record;PressStick();
                var dodge=deck.instruments.transform.Find("桶滚").GetComponent<Button>();
                for(n=0;n<480;n++){
                    float t=n/24f;
                    Vector2 steering=t<1.4f?new Vector2(.12f,.03f):new Vector2(Mathf.Sin(t*1.62f)*.47f,Mathf.Cos(t*1.29f)*.22f);
                    Steer(steering);
                    if(n==7 || n==295)Scan();
                    if(n==34 || n==330)Fire();
                    if(n==145 || n==390)dodge.onClick.Invoke();
                    // Showcase Chain Lightning: tap 3 enemies at n=190 (capture selection frame at 194!), tap 4th at 196 (capture live 4-hop crackling bolt at 201!)
                    if(n==190 && rail.LightningReady){
                        rail.BeginOrFireLightning();
                        int p=0;
                        for(int k=0;k<rail.Targets.Count && p<3;k++) if(rail.AddLightningTarget(rail.Targets[k])) p++;
                    }
                    if(n==196 && rail.LightningSelecting){
                        for(int k=0;k<rail.Targets.Count && rail.LightningSelecting;k++) rail.AddLightningTarget(rail.Targets[k]);
                    }
                    if(n==285){rail.Pilot.AddUltimateCharge(100f);rail.Pilot.TryActivateUltimate();}
                    yield return null;
                    cam.Render();var prev=RenderTexture.active;
                    try{RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();}
                    finally{RenderTexture.active=prev;}
                    File.WriteAllBytes(Path.Combine(frames,"frame"+n.ToString("D3")+".jpg"),image.EncodeToJPG(90));
                    if(n==194 || n==201 || n==334)File.WriteAllBytes(Path.Combine(Output,"Rail-"+n+".png"),image.EncodeToPNG());
                }
                using(var w=new BinaryWriter(File.Create(Path.Combine(Output,"Raid-sound.wav")))){
                    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+mix.Length*2);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                    w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(22050);w.Write(44100);w.Write((short)2);w.Write((short)16);
                    w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(mix.Length*2);foreach(float sample in mix)w.Write((short)(Mathf.Clamp(sample,-1,1)*32767));
                }
                Assert.GreaterOrEqual(rail.PeakLocks,3);Assert.GreaterOrEqual(rail.weapons.MissileHits,3);
                Assert.Greater(rail.Rolls,0);Assert.Greater(rail.Flybys,0);Assert.Greater(rail.BridgesPassed,0);
                Debug.LogFormat("Flight capture: clock {0:F2}, locks {1}, missiles {2}, hits {3}, rolls {4}, flybys {5}, bridges {6}",rail.Clock,rail.PeakLocks,rail.weapons.MissilesFired,rail.weapons.MissileHits,rail.Rolls,rail.Flybys,rail.BridgesPassed);
            }finally{rail.SoundPlayed-=record;cam.targetTexture=original;Time.captureFramerate=oldRate;RenderTexture.ReleaseTemporary(rt);Object.Destroy(image);}
        }
    }
}
