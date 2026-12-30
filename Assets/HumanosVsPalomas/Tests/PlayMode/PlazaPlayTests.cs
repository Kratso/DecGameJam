using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        TeamTest game;
        Scene market;

        [UnitySetUp]
        public IEnumerator OpenMarket()
        {
            yield return SceneManager.LoadSceneAsync("ElMercado", LoadSceneMode.Additive);
            market = SceneManager.GetSceneByName("ElMercado");
            SceneManager.SetActiveScene(market);
            TeamTest.Begin();
            yield return null;
            game = Object.FindAnyObjectByType<TeamTest>();
            Assert.IsTrue(game && game.Session);
        }

        [UnityTearDown]
        public IEnumerator CloseMarket()
        {
            if (game && game.Session.Online)
            {
                game.Session.Leave();
                yield return WaitForStop();
            }
            if (market.isLoaded)
                yield return SceneManager.UnloadSceneAsync(market);
            yield return null;
            Assert.IsFalse(NetworkManager.Singleton);
        }

        [UnityTest]
        public IEnumerator EveryPermittedTeamHasClearStarts()
        {
            var positions = new HashSet<Vector3>();
            var layout = game.Session.Layout;
            Physics.SyncTransforms();
            foreach (bool bird in new[] { false, true })
            {
                for (int i = 0; i < PlazaSession.Capacity - 1; ++i)
                {
                    Vector3 feet = PlazaRoom.SpawnPose(layout, bird, i).position;
                    Assert.IsTrue(positions.Add(feet), $"Duplicate spawn {feet}");
                    Assert.IsTrue(Physics.Raycast(feet + Vector3.up * .1f, Vector3.down, .2f),
                        $"No support at {feet}");
                    float radius = bird ? .12f : .28f;
                    Assert.IsFalse(Physics.CheckCapsule(feet + Vector3.up * (radius + .02f),
                        feet + Vector3.up * (bird ? .23f : 1.48f), radius), $"Blocked start at {feet}");
                }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator OfflineTeamsStillUseTheirOwnControls()
        {
            game.Session.Join("not a lobby");
            Assert.IsFalse(game.Session.Online);
            game.Choose(TeamTest.Team.Human);
            Assert.IsTrue(game.Player.GetComponent<HumanControls>());
            var human = game.Player;
            game.Choose(TeamTest.Team.Paloma);
            Assert.IsTrue(game.Player.GetComponent<PigeonControls>());
            Assert.AreEqual(PigeonMotor.Mode.Perch, game.Player.GetComponent<PigeonMotor>().Current);
            yield return null;
            Assert.IsFalse(human);
            Assert.IsFalse(game.Session.Voice.Talking);
        }

        sealed class TestMicrophone : VoiceCapture.IDevice
        {
            public bool Available { get; set; }
            public int Position { get; set; }
            public bool Denied;
            public int Opens, Closes;

            public AudioClip Open()
            {
                ++Opens;
                if (Denied) throw new System.UnauthorizedAccessException();
                var clip = AudioClip.Create("Test microphone", Opus.Samples * 8, 2, Opus.Rate, false);
                var pcm = new float[clip.samples * 2];
                for (int i = 0; i < clip.samples; ++i)
                    pcm[i * 2] = (i / Opus.Samples + 1) / 8f;
                Assert.IsTrue(clip.SetData(pcm, 0));
                return clip;
            }

            public void Close() => ++Closes;
        }

        [UnityTest]
        public IEnumerator MicrophoneNeedsAFreshPressAndDropsOldSpeech()
        {
            var device = new TestMicrophone();
            var frames = new List<int>();
            var mic = new VoiceCapture(samples => frames.Add(Mathf.RoundToInt(samples[0] * 16)), device);
            mic.Tick(true, true, true);
            Assert.AreEqual("No microphone found", mic.Error);
            device.Available = true;
            device.Denied = true;
            mic.Tick(true, true, true);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual("Check microphone access", mic.Error);

            device.Denied = false;
            mic.Tick(false, true, true);
            mic.Tick(true, false, true);
            Assert.AreEqual(1, device.Opens);
            mic.Tick(true, true, true);
            Assert.IsTrue(mic.Recording);
            Assert.IsNull(mic.Error);
            device.Position = Opus.Samples;
            mic.Tick(true, false, true);
            device.Position = 7 * Opus.Samples;
            mic.Tick(true, false, true);
            device.Position = Opus.Samples;
            mic.Tick(true, false, true);
            CollectionAssert.AreEqual(new[] { 1, 6, 7, 8, 1 }, frames);
            mic.Tick(false, false, true);
            mic.Tick(true, false, true);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual(1, device.Closes);
            device.Position = 0;
            mic.Tick(true, true, true);
            mic.Tick(true, false, false);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual(2, device.Closes);
            mic.Tick(true, true, true);
            device.Position = -1;
            mic.Tick(true, false, true);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual(3, device.Closes);
            Assert.AreEqual(5, frames.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ASecondBirdFindsItsOwnSpotOnABusyRoof()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var start = session.Perches[0];
            var bird = Object.Instantiate(session.Pigeon, start.position, start.rotation);
            bird.GetComponent<PigeonMotor>().PerchAt(start);
            bird.NetworkObject.SpawnAsPlayerObject(0, true);
            game.PauseControls();
            var other = Object.Instantiate(session.Pigeon, start.position + Vector3.up, start.rotation);
            var motor = other.GetComponent<PigeonMotor>();
            motor.TakeOff();
            var spot = PigeonControls.NearestPerch(motor, session.Perches, session);
            Assert.IsTrue(spot);
            Assert.AreNotSame(start, spot);
            Assert.AreEqual(.65f, Vector3.Distance(start.position, spot.position), .01f);
            Assert.IsTrue(motor.TryPerch(spot));
            Object.Destroy(other.gameObject);
            var first = bird.GetComponent<PigeonMotor>();
            first.TakeOff();
            Assert.IsTrue(session.IsFree(start));
            Assert.IsTrue(first.TryPerch(start));
            Assert.IsFalse(session.IsFree(start));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CanHostLeaveAndHostAgainWithoutDuplicatePlayers()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            for (int attempt = 0; attempt < 2; ++attempt)
            {
                session.StartSession(true, transport);
                yield return null;
                Assert.IsTrue(session.Manager.IsHost && session.Manager.IsConnectedClient);
                Assert.AreEqual(1, session.Room.Count);
                Assert.IsFalse(session.Room.CanDraw);
                session.Room.Draw();
                Assert.IsFalse(session.InRound);
                var avatar = Object.Instantiate(session.Human, session.Layout.HumanStarts[0].position, Quaternion.identity);
                avatar.NetworkObject.SpawnAsPlayerObject(NetworkManager.ServerClientId, true);
                yield return null;
                Assert.IsFalse(game.Player, "spawning a private seat must not grant control");
                Assert.IsFalse(avatar.GetComponent<HumanControls>());
                session.Street.OpenRound(session.Crowd, new List<PlazaAvatar> { avatar });
                Assert.AreEqual(game.Player, avatar.gameObject);
                Assert.IsTrue(avatar.GetComponent<HumanControls>());
                Assert.AreEqual(1, session.Avatars.Count);
                Assert.IsFalse(session.Voice.Talking);
                yield return Until(() => session.Crowd.HostSteps >= 2, 3);
                int first = session.Crowd.HostTick, steps = session.Crowd.HostSteps;
                yield return Until(() => session.Crowd.HostTick >= first + 12, 3);
                Assert.AreEqual(session.Crowd.HostTick - first, session.Crowd.HostSteps - steps);
                session.Leave();
                yield return WaitForStop();
                Assert.AreEqual(0, session.Avatars.Count);
                Assert.IsFalse(game.Player);
                Assert.IsTrue(game.MenuOpen);
                Assert.IsFalse(session.Street.Ready);
                Assert.AreEqual(0, session.Crowd.HostSteps);
                Assert.IsTrue(session.Crowd.Running);
            }
            game.Choose(TeamTest.Team.Human);
            Assert.IsTrue(game.Player);
        }

        [UnityTest]
        public IEnumerator TheSameLookRendersOnceForBothShoppersOnHostAndGuest()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var avatar = Object.Instantiate(session.Human, Vector3.zero, Quaternion.identity);
            avatar.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId, true);
            session.Street.OpenRound(session.Crowd, new List<PlazaAvatar> { avatar });
            game.PauseControls();
            var neighbour = session.Crowd.People.Find(w => w.Look == avatar.Look);
            Assert.NotNull(neighbour, "The starting crowd should include every outfit");
            var prefab = session.Crowd.Cast[avatar.Look];
            foreach (var part in avatar.GetComponentsInChildren<Renderer>(true))
                Assert.IsFalse(part.enabled, "A second mesh or shadow reveals the player");

            var guest = new StreetView();
            try
            {
                guest.Start(1, 0, 0);
                foreach (var (body, shown) in session.Street.Bodies())
                {
                    if (shown != avatar.Shown && shown != neighbour.Actor.transform) continue;
                    Assert.AreEqual(avatar.Look, body.Look);
                    CheckLook(prefab, shown, (body.Hold & PublicBody.Pose.Spare) != 0);
                    guest.Show(0, body);
                }
                guest.Tick(0, 1f / 30, session.Crowd);
                Assert.AreEqual(2, guest.Count);
                foreach (var (body, shown) in guest.Bodies())
                {
                    CheckLook(prefab, shown, (body.Hold & PublicBody.Pose.Spare) != 0);
                    var source = session.Street.Find(body.Id, body.Generation);
                    Assert.Less(Vector3.Distance(source.position, shown.position), .001f);
                }
            }
            finally { guest.Clear(); }
        }

        static void CheckLook(GameObject prefab, Transform shown, bool spare)
        {
            Assert.AreEqual(2, shown.gameObject.layer);
            // Unity derives the world scale through the body's rotation, so it can be off by a rounding step.
            Assert.Less(Vector3.Distance(prefab.transform.localScale, shown.lossyScale), .00001f);
            var animator = shown.GetComponent<Animator>();
            var original = prefab.GetComponent<Animator>();
            Assert.IsFalse(animator.applyRootMotion);
            Assert.AreSame(original.avatar, animator.avatar);
            Assert.AreSame(original.runtimeAnimatorController, animator.runtimeAnimatorController);
            Assert.IsTrue(animator.GetBoneTransform(HumanBodyBones.LeftHand));
            Assert.IsTrue(animator.GetBoneTransform(HumanBodyBones.RightHand));
            // The painted cast uses exactly one skinned renderer at each distance.
            // A second renderer outside the LOD group could reveal the controlled shopper.
            var expected = prefab.GetComponent<LODGroup>().GetLODs();
            // Everybody arrives in one of the look's two outfits. The public flag says which.
            var fitted = Object.Instantiate(prefab);
            Outfits.Wear(fitted, spare);
            var meshes = fitted.GetComponent<LODGroup>().GetLODs()
                .Select(level => ((SkinnedMeshRenderer)level.renderers[0]).sharedMesh).ToArray();
            Object.Destroy(fitted);
            var group = shown.GetComponent<LODGroup>();
            Assert.AreEqual(LODFadeMode.None, group.fadeMode);
            var levels = group.GetLODs();
            Assert.AreEqual(3, levels.Length);
            Assert.AreEqual(expected.Length, levels.Length);
            Assert.AreEqual(levels.Length, shown.GetComponentsInChildren<Renderer>(true).Length);
            var distinct = new HashSet<Renderer>();
            for (int i = 0; i < levels.Length; ++i)
            {
                Assert.AreEqual(1, levels[i].renderers.Length);
                Assert.AreEqual(expected[i].screenRelativeTransitionHeight, levels[i].screenRelativeTransitionHeight);
                var skin = (SkinnedMeshRenderer)levels[i].renderers[0];
                var model = (SkinnedMeshRenderer)expected[i].renderers[0];
                Assert.IsTrue(distinct.Add(skin) && skin.enabled && skin.gameObject.activeInHierarchy);
                Assert.AreSame(meshes[i], skin.sharedMesh);
                Assert.AreSame(model.sharedMaterial, skin.sharedMaterial);
                Assert.AreEqual(model.shadowCastingMode, skin.shadowCastingMode);
                Assert.AreEqual(model.receiveShadows, skin.receiveShadows);
            }
        }

        [UnityTest]
        public IEnumerator GuestStrideFollowsTheInterpolatedPathThroughATurnAndStop()
        {
            var guest = new StreetView();
            foreach (int rate in new[] { 24, 120 })
            {
                var start = new Vector3(-11, 0, 0);
                var body = new PublicBody { Id = 1, Generation = 1, Look = 0, Position = start };
                guest.Start(1, 0, 0);
                guest.Show(0, body);
                guest.Tick(0, 0, game.Session.Crowd);
                try
                {
                    var shown = guest.Find(body.Id, body.Generation);
                    var animator = shown.GetComponent<Animator>();
                    int tick = 0;
                    for (int frame = 1; frame <= 3 * rate; ++frame)
                    {
                        // Feed the same 30 Hz public samples independently of the display rate.
                        while (tick < frame * PlazaSession.TickRate / rate)
                        {
                            float seconds = ++tick / (float)PlazaSession.TickRate;
                            body.Position = start + Vector3.forward * (1.4f * Mathf.Clamp01(seconds))
                                + Vector3.right * (2.85f * Mathf.Clamp01(seconds - 1));
                            body.Yaw = seconds <= 1 ? 0 : 90;
                            guest.Advance(tick, seconds);
                            guest.Move(tick, body);
                        }
                        guest.Tick(frame / (double)rate, 1f / rate, game.Session.Crowd);
                        if (frame == rate)
                            Assert.That(animator.GetFloat("Speed"), Is.InRange(1.15f, 1.35f), "walk");
                        if (frame == 2 * rate)
                            Assert.Greater(animator.GetFloat("Speed"), 1.9f, "run");
                    }
                    Assert.Less(animator.GetFloat("Speed"), .01f, "queue stop");
                    Assert.Less(Vector3.Distance(shown.position, PedestrianVisual.Ground(body.Position)), .001f);
                    Assert.Less(Quaternion.Angle(shown.rotation, Quaternion.Euler(0, 90, 0)), .01f);
                }
                finally { guest.Forget(); }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator MotionCannotConsumeAReliableActionInFlight()
        {
            var guest = new StreetView();
            var crowd = game.Session.Crowd;
            var body = new PublicBody { Id = 7, Generation = 1, Position = new Vector3(-11, 0, 0) };
            guest.Start(1, 10, 0);
            guest.Show(10, body);
            guest.Tick(0, 0, crowd);
            try
            {
                body.Gestures = 1;
                body.ActionTick = 12;
                guest.Advance(14, .13);
                guest.Repair(14, body);
                guest.Tick(.3, .3f, crowd);
                Assert.Zero(guest.Bodies()[0].Item1.Gestures, "motion must wait for the reliable action");
                Assert.IsTrue(guest.Change(12, body));
                guest.Tick(.34, .04f, crowd);
                Assert.AreEqual(1, guest.Bodies()[0].Item1.Gestures);
                Assert.IsFalse(guest.Change(12, body));
                guest.Tick(1, .66f, crowd);
                Assert.AreEqual(12, guest.Bodies()[0].Item1.ActionTick);
                yield return null;
            }
            finally { guest.Clear(); }
        }

        [UnityTest]
        public IEnumerator RepairRestoresTheHeldPoseWithoutReplayingAnOlderGesture()
        {
            var guest = new StreetView();
            var crowd = game.Session.Crowd;
            var body = new PublicBody { Id = 3, Generation = 1, Position = new Vector3(-11, 0, 0) };
            guest.Start(1, 10, 0);
            guest.Show(10, body);
            guest.Tick(0, 0, crowd);
            try
            {
                var previous = body;
                body.Hold = PublicBody.Pose.Carrying;
                body.Gestures = 1;
                body.ActionTick = 11;
                guest.Advance(16, .2);
                guest.Repair(16, body);
                guest.Tick(1, 1, crowd);
                var shown = guest.Find(3, 1);
                Assert.AreEqual(body.Hold, guest.Bodies()[0].Item1.Hold);
                Assert.IsTrue(guest.Change(11, body), "a reliable change overtaken by a repair");
                Assert.IsFalse(guest.Change(11, body), "a duplicate packet");
                guest.Repair(12, previous);
                guest.Tick(1.1, .1f, crowd);
                Assert.AreEqual(body.ActionTick, guest.Bodies()[0].Item1.ActionTick);
                Assert.AreEqual(body.Hold, guest.Bodies()[0].Item1.Hold);
                yield return null;
                Assert.AreEqual(Walker.GroundPath, shown.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).fullPathHash);
                Assert.IsTrue(guest.Hide(20, 3, 1));
                guest.Tick(2, 1, crowd);
                Assert.AreEqual(0, guest.Count);
                Assert.IsFalse(guest.Show(21, previous));
                body.Generation = 2;
                Assert.IsTrue(guest.Show(22, body));
                guest.Tick(3, 1, crowd);
                guest.Move(23, previous);
                guest.Repair(23, previous);
                guest.Tick(4, 1, crowd);
                Assert.IsFalse(guest.Find(3, 1));
                Assert.IsTrue(guest.Find(3, 2));
                Assert.AreEqual(body.Hold, guest.Bodies()[0].Item1.Hold);
            }
            finally { guest.Clear(); }
        }

        [UnityTest]
        public IEnumerator TheFeetStopAtAWallEvenWithRunHeld()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var start = new Vector3(-11, 0, 0);
            var avatar = Object.Instantiate(session.Human, start, Quaternion.identity);
            avatar.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId, true);
            session.Street.OpenRound(session.Crowd, new List<PlazaAvatar> { avatar });
            game.PauseControls();
            // Use an empty aisle to avoid a passer-by changing the stopping distance.
            session.Crowd.Close();
            var animator = avatar.Body.GetComponent<Animator>();
            var wall = new GameObject("Test wall").AddComponent<BoxCollider>();
            wall.transform.position = start + new Vector3(0, 1, 2.5f);
            wall.size = new Vector3(3, 2, .2f);
            Physics.SyncTransforms();
            float previous = Time.captureDeltaTime;
            try
            {
                foreach (int rate in new[] { 24, 120 })
                {
                    Time.captureDeltaTime = 1f / rate;
                    yield return null;
                    Place(avatar, start);
                    avatar.GetComponent<HumanMotor>().Resume(start, Quaternion.identity, Vector3.zero);
                    Physics.SyncTransforms();
                    // A frame may straddle more than one network tick. Sample exactly after the
                    // fifteenth and forty-fifth steps, independent of when the coroutine resumes.
                    int steps = 0;
                    float pace = -1, runningAt = -1, idle = -1, stoppedAt = -1;
                    void Sample()
                    {
                        if (++steps == 15)
                        {
                            pace = animator.GetFloat("Speed");
                            runningAt = avatar.Body.transform.position.z;
                        }
                        if (steps == 45)
                        {
                            idle = animator.GetFloat("Speed");
                            stoppedAt = avatar.Body.transform.position.z;
                        }
                    }
                    var clock = session.Manager.NetworkTickSystem;
                    avatar.Drive(Vector3.forward, 0, true);
                    clock.Tick += Sample;
                    try { yield return Until(() => steps >= 45, 8); }
                    finally
                    {
                        clock.Tick -= Sample;
                        avatar.StopInput();
                    }
                    Assert.That(runningAt, Is.InRange(.9f, 1.1f), $"15 steps at {rate} fps");
                    Assert.Greater(pace, 1.8f, $"running at {rate} fps, z={runningAt}");
                    Assert.That(stoppedAt, Is.InRange(2f, 2.25f));
                    Assert.Less(idle, .02f, $"against wall at {rate} fps");
                }
            }
            finally
            {
                Time.captureDeltaTime = previous;
                Object.Destroy(wall.gameObject);
                session.Street.Close();
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AHumanLeavesByAStreetAndComesBackAsSomebodyNew()
        {
            var session = game.Session;
            Assert.IsTrue(session.Crowd.Running, "solo crowd");
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            Assert.IsFalse(session.Crowd.Running);
            Assert.AreEqual(0, session.Crowd.People.Count, "empty plaza behind the lobby");

            // The one player stands in the south street, so nobody is left to watch the exits.
            var avatar = Object.Instantiate(session.Human, new Vector3(0, 0, -31.5f), Quaternion.identity);
            avatar.NetworkObject.CheckObjectVisibility = id => id == NetworkManager.ServerClientId;
            avatar.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId, true);
            session.Street.OpenRound(session.Crowd, new List<PlazaAvatar> { avatar });
            int people = session.Street.Count;
            Assert.That(people, Is.InRange(25, 35), "20 + 4 + up to 10 neighbours and the player");
            var ids = new HashSet<byte>();
            foreach (var (body, _) in session.Street.Bodies())
                Assert.IsTrue(body.Id != 0 && ids.Add(body.Id));
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(avatar.Shown && avatar.CanLeave);
            foreach (var part in avatar.GetComponentsInChildren<Renderer>())
                Assert.IsFalse(part.enabled);
            byte before = IdOf(avatar);

            avatar.ActRpc(PlazaAvatar.Action.Interact, default);
            Assert.AreEqual(PlazaAvatar.Stage.Leaving, avatar.Outing.Stage);
            Assert.IsFalse(avatar.GetComponent<HumanMotor>().enabled);
            // The test player draws over 1,000 frames a second. A walk from a standstill must start there too.
            var trail = new System.Text.StringBuilder();
            for (int i = 0; i < 30 && !avatar.Away; ++i)
            {
                float near = float.PositiveInfinity;
                foreach (var walker in session.Crowd.People)
                    if (walker.Actor != avatar.Body)
                        near = Mathf.Min(near, Vector3.Distance(walker.Position, avatar.Body.transform.position));
                trail.Append($"\n{i} {avatar.Outing.Stage} {avatar.Outing.Note} {avatar.Body.transform.position} next {near:F2} fps {1 / Time.smoothDeltaTime:F0}");
                yield return new WaitForSecondsRealtime(1);
            }
            Assert.IsTrue(avatar.Away, trail.ToString());
            Assert.IsFalse(avatar.Shown);
            Assert.AreEqual(PlazaAvatar.Tasks.None, avatar.Done, "no credit for leaving alone");
            yield return new WaitForSeconds(.2f);
            foreach (var (body, _) in session.Street.Bodies())
                Assert.AreNotEqual(before, body.Id);

            yield return Until(() => avatar.Outing.Stage == PlazaAvatar.Stage.None, 60);
            Assert.AreEqual(PlazaAvatar.Tasks.Street, avatar.Done, "one errand");
            Assert.IsTrue(avatar.GetComponent<HumanMotor>().enabled && avatar.GetComponent<CharacterController>().enabled);
            Assert.IsTrue(PlazaCrowd.Inside(avatar.transform.position));
            Assert.AreNotEqual(before, IdOf(avatar));
            Assert.IsFalse(avatar.CanLeave);

            session.Leave();
            yield return WaitForStop();
            Assert.AreEqual(0, session.Street.Count);
            Assert.IsTrue(session.Crowd.Running, "solo crowd again");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AHumanQueuesBetweenNeighboursAndIsPaidOnce()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var avatar = Object.Instantiate(session.Human, new Vector3(0, 0, 0), Quaternion.identity);
            avatar.NetworkObject.CheckObjectVisibility = id => id == NetworkManager.ServerClientId;
            avatar.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId, true);
            session.Street.OpenRound(session.Crowd, new List<PlazaAvatar> { avatar });
            game.PauseControls();
            var line = session.Crowd.LineAt(session.Layout.Newsstand.position);
            Assert.AreEqual(Errand.Paper, line.Kind);
            Assert.AreEqual(4, line.Count, "four neighbours start in line");
            // A stale prompt at the kiosk is not permission to join from across the plaza.
            avatar.Body.transform.position = line.Slot(0);
            Assert.AreEqual(PlazaAvatar.Offer.Line, avatar.Available);
            Assert.IsNull(session.Crowd.LineAt(avatar.transform.position));
            avatar.ActRpc(PlazaAvatar.Action.Interact, default);
            Assert.AreEqual(PlazaAvatar.Step.None, avatar.AtStop.Step);
            Assert.IsTrue(avatar.GetComponent<HumanMotor>().enabled);
            Assert.AreEqual(4, line.Count);
            Time.timeScale = 3;
            try
            {
                Place(avatar, line.Slot(3) + line.Side);
                yield return null;
                Assert.AreEqual(PlazaAvatar.Offer.Line, avatar.Available);
                avatar.ActRpc(PlazaAvatar.Action.Interact, default);
                yield return null;
                Assert.AreEqual(PlazaAvatar.Refusal.LineFull, avatar.AtStop.Refusal);

                yield return Until(() => line.Count == 3, 30);
                Place(avatar, line.Slot(0) + line.Side * 1.2f);
                avatar.ActRpc(PlazaAvatar.Action.Interact, default);
                yield return null;
                Assert.AreEqual(PlazaAvatar.Refusal.GoToBack, avatar.AtStop.Refusal);
                Assert.IsTrue(avatar.GetComponent<HumanMotor>().enabled);

                // Somebody who only stands in the lane cannot stop the line for good.
                yield return Until(() => line.Count > 1, 30);
                var blockedOut = line.At(1);
                Place(avatar, line.Slot(0) - line.Face * .1f);
                yield return Until(() => blockedOut.Line == null, 30);
                Place(avatar, new Vector3(0, 0, 0));

                // Give up the place before the paper changes hands.
                yield return JoinLine(avatar, line);
                Assert.Greater(avatar.AtStop.Place, 1, "somebody is ahead");
                int count = line.Count;
                avatar.ActRpc(PlazaAvatar.Action.Interact, default);
                Assert.AreEqual(count, line.Count, "a repeated request takes no second place");
                yield return Until(() => avatar.AtStop.Step == PlazaAvatar.Step.Buying, 60);
                Interrupt(avatar);
                Assert.AreNotEqual(avatar.Body, line.Count > 0 ? line.At(0).Actor : null, "the place is free at once");
                yield return Until(() => avatar.AtStop.Step == PlazaAvatar.Step.None, 5);
                Assert.IsFalse(avatar.Carrying);
                Assert.AreEqual(PlazaAvatar.Tasks.None, avatar.Done);
                Assert.IsTrue(avatar.GetComponent<HumanMotor>().enabled && avatar.GetComponent<CharacterController>().enabled);

                // Then stay for it, and leave straight afterwards.
                yield return JoinLine(avatar, line);
                yield return Until(() => avatar.Carrying, 60);
                Assert.AreEqual(PlazaAvatar.Tasks.Paper, avatar.Done);
                Interrupt(avatar);
                yield return Until(() => avatar.AtStop.Step == PlazaAvatar.Step.None, 5);
                Assert.IsTrue(avatar.Carrying, "the paper stays in the hand");
                Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, avatar.Body.GetComponent<Animator>().cullingMode);
                Assert.IsTrue(avatar.Body.transform.Find("FoldedPaper(Clone)").gameObject.activeInHierarchy);
                Assert.AreEqual(PlazaAvatar.Tasks.Paper, avatar.Done);

                Place(avatar, new Vector3(-11, 0, 0));
                yield return null;
                Assert.AreEqual(PlazaAvatar.Offer.Read, avatar.Available);
                avatar.ActRpc(PlazaAvatar.Action.Interact, default);
                yield return null;
                Assert.AreEqual(PlazaAvatar.Step.Reading, avatar.AtStop.Step);
                yield return Until(() => avatar.AtStop.Step == PlazaAvatar.Step.None, 15);
                Assert.IsFalse(avatar.Carrying);
                Assert.AreEqual(AnimatorCullingMode.CullUpdateTransforms, avatar.Body.GetComponent<Animator>().cullingMode);
                Assert.IsFalse(avatar.Body.transform.Find("FoldedPaper(Clone)").gameObject.activeInHierarchy);

                // A second paper looks the same and changes nothing. This time the body steps aside by itself.
                yield return JoinLine(avatar, line);
                yield return Until(() => avatar.AtStop.Step == PlazaAvatar.Step.SteppingAside, 60);
                yield return Until(() => avatar.AtStop.Step == PlazaAvatar.Step.None, 15);
                Assert.IsTrue(avatar.Carrying);
                Assert.AreEqual(PlazaAvatar.Tasks.Paper, avatar.Done);
                for (int i = 0; i < line.Count; ++i)
                    Assert.AreNotEqual(avatar.Body, line.At(i).Actor);
            }
            finally
            {
                Time.timeScale = 1;
            }
        }

        static void Place(PlazaAvatar avatar, Vector3 point)
        {
            var controller = avatar.GetComponent<CharacterController>();
            controller.enabled = false;
            avatar.transform.position = point;
            controller.enabled = true;
            // The visible body follows on the next frame. The request is checked against both.
            avatar.Body.transform.position = point;
        }

        static IEnumerator JoinLine(PlazaAvatar avatar, ErrandLine line)
        {
            float end = Time.realtimeSinceStartup + 40;
            while (avatar.AtStop.Step != PlazaAvatar.Step.InLine && Time.realtimeSinceStartup < end)
            {
                if (line.Count > 0 && line.HasRoom(false))
                {
                    Place(avatar, line.Tail);
                    avatar.ActRpc(PlazaAvatar.Action.Interact, default);
                }
                yield return null;
            }
            string people = "";
            for (int i = 0; i < line.Count; ++i)
                people += $" {line.At(i).State} {line.At(i).Position}";
            Assert.AreEqual(PlazaAvatar.Step.InLine, avatar.AtStop.Step, $"{avatar.AtStop.Refusal}, line{people}");
        }

        // Let go of the keys, then press one.
        static void Interrupt(PlazaAvatar avatar)
        {
            avatar.Drive(Vector3.zero, 0, false);
            avatar.Drive(Vector3.back, 0, false);
            avatar.Drive(Vector3.zero, 0, false);
        }

        byte IdOf(PlazaAvatar avatar)
        {
            foreach (var (body, shown) in game.Session.Street.Bodies())
                if (shown == avatar.Shown)
                    return body.Id;
            Assert.Fail("The player is not in the street");
            return 0;
        }

        static IEnumerator Until(System.Func<bool> ready, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!ready() && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.IsTrue(ready());
        }

        IEnumerator WaitForStop()
        {
            float until = Time.realtimeSinceStartup + 6;
            while (game.Session.Online && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.IsFalse(game.Session.Online);
        }
    }
}
