using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GreedLast
{
    internal sealed class GreedLastRunCorridor : IDisposable
    {
        private const float ModuleLength = 8f;
        private const float CameraHeight = 1.69f;
        private const float CameraFollowDistance = 3.32f;
        private const float ForkExitSpacing = 8f;
        private const float ForkTravelSpeed = 11f;
        private const float GroundTrapRetreatDistance = 7.2f;
        private const int OfferingPortalBay = 5;
        private const int OfferingHallBay = 6;
        private const int CorePortalBay = 7;
        private const int CoreHallBay = 8;
        private const int BayKinds = 9;
        private const int CorridorLayer = 31;
        private static readonly int ModuleDistanceProperty = Shader.PropertyToID("_CorridorStart");
        private static readonly int TrapWarningProperty = Shader.PropertyToID("_TrapWarning");
        private static readonly int TrapTelegraphProperty = Shader.PropertyToID("_TrapTelegraph");
        private static readonly int FireTravelProperty = Shader.PropertyToID("_FireTravel");

        private readonly GameObject stage;
        private readonly Camera camera;
        private readonly GreedLastCorridorRunner runnerModel;
        private readonly Material stone;
        private readonly Material fire;
        private readonly Mesh[] moduleMeshes;
        private readonly Mesh resonanceMesh;
        private readonly Mesh warningMarkMesh;
        private readonly Mesh forkMesh;
        private readonly Transform[] forkExitSleeves = new Transform[3];
        private readonly Transform resonanceCore;
        private readonly WorldTrap[] traps;
        private readonly WorldTrap[] courseTraps;
        private readonly Texture2D contactShadowTexture;
        private readonly Transform[] modules = new Transform[9];
        private readonly Mesh[,] curvedMeshes = new Mesh[9, BayKinds];
        private readonly RunRoute route = new RunRoute();
        private readonly Dictionary<float, RunRoute.Pose> routeSections = new Dictionary<float, RunRoute.Pose>();
        private readonly MaterialPropertyBlock stonePosition = new MaterialPropertyBlock();
        private readonly Vector3[][] moduleVertices;
        private readonly Vector3[][] curvedVertices;
        private RenderTexture target;
        private int firstModule = int.MinValue;
        private float renderedDistance = -1f;
        private float renderedRoll;
        private float renderedResponse;
        private float renderedRetrieval = -1f;
        private float renderedResultBlend;
        private bool renderedRunning;
        private bool renderedLobby;
        private bool trackingTurn;
        private bool turnWasPaused;
        private string turnPatternId;
        private float turnElapsed;
        private int forkModule = int.MinValue;
        private int forkChapter;
        private int forkExit = -1;
        private float previousCourseDistance = -1f;
        private float forkDistanceOffset;
        private float forkTravelDistance;

        internal Texture Texture => target;
        internal Sprite ContactShadow { get; }
        internal Vector3 RunnerGroundViewport { get; private set; }
        internal float RunnerHeading { get; private set; }
        internal bool HasRunnerModel => runnerModel != null;
        internal bool HasRunnerGroundShadow => runnerModel?.HasGroundShadow == true;
        internal bool CorePickupVisible => resonanceCore.gameObject.activeSelf;
        internal bool RouteChoiceVisible { get; private set; }
        internal bool RouteTraversalActive { get; private set; }

        internal float MeasureForkLateralOffset()
        {
            if (forkModule == int.MinValue) return 0f;
            RunRoute.Pose entry = route.Sample(forkModule * ModuleLength);
            return Vector3.Dot(route.Sample(renderedDistance).Position - entry.Position, entry.Rotation * Vector3.right);
        }

        internal static GreedLastRunCorridor Create()
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            Shader shader = Resources.Load<Shader>("GreedLast/RunCorridorStone");
            return shader != null && shader.isSupported ? new GreedLastRunCorridor(shader) : null;
        }

        private GreedLastRunCorridor(Shader shader)
        {
            // Keep the private stage outside the scene cameras' view, including scenes the UI persists through.
            stage = new GameObject("Greed forward corridor") { hideFlags = HideFlags.HideAndDontSave, layer = CorridorLayer };
            UnityEngine.Object.DontDestroyOnLoad(stage);
            stage.transform.position = Vector3.up * 600f;
            var cameraObject = new GameObject("Greed corridor camera") { hideFlags = HideFlags.HideAndDontSave, layer = CorridorLayer };
            cameraObject.transform.SetParent(stage.transform, false);
            camera = cameraObject.AddComponent<Camera>();
            camera.hideFlags = HideFlags.HideAndDontSave;
            camera.enabled = false;
            camera.fieldOfView = 52f;
            camera.nearClipPlane = 0.22f;
            camera.farClipPlane = 62f;
            camera.cullingMask = 1 << CorridorLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(17, 28, 32, 255);
            camera.allowHDR = false;
            camera.allowMSAA = true;
            contactShadowTexture = BuildContactShadow();
            runnerModel = GreedLastCorridorRunner.Create(stage.transform, contactShadowTexture);

            stone = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            stone.SetTexture("_Relief", Resources.Load<Texture2D>("GreedLast/TempleSandstoneRelief"));
            stone.SetTexture("_StoneSurface", Resources.Load<Texture2D>("GreedLast/TempleSandstoneSurface"));
            stone.SetTexture("_PavingSurface", Resources.Load<Texture2D>("GreedLast/SanctuaryPaving"));
            stone.SetTexture("_BronzeSurface", Resources.Load<Texture2D>("GreedLast/SanctuaryBronze"));
            Shader fireShader = Resources.Load<Shader>("GreedLast/RunCorridorFire");
            if (fireShader != null && fireShader.isSupported)
                fire = new Material(fireShader) { hideFlags = HideFlags.HideAndDontSave };
            resonanceMesh = BuildResonanceCore();
            resonanceCore = CreateStoneMesh("Resonance core pickup", resonanceMesh);
            resonanceCore.gameObject.SetActive(false);
            warningMarkMesh = BuildWarningInlay();
            moduleMeshes = new Mesh[BayKinds];
            moduleVertices = new Vector3[moduleMeshes.Length][];
            curvedVertices = new Vector3[moduleMeshes.Length][];
            for (int bay = 0; bay < moduleMeshes.Length; bay++)
            {
                moduleMeshes[bay] = BuildModule(fire != null, bay);
                moduleVertices[bay] = moduleMeshes[bay].vertices;
                curvedVertices[bay] = new Vector3[moduleVertices[bay].Length];
            }
            Material[] corridorMaterials = fire != null ? new[] { stone, fire } : new[] { stone };
            for (int i = 0; i < modules.Length; i++)
            {
                modules[i] = CreateStoneMesh("Stone corridor module", moduleMeshes[0]);
                modules[i].GetComponent<MeshRenderer>().sharedMaterials = corridorMaterials;
            }
            forkMesh = BuildForkRoom(fire != null);
            for (int i = 0; i < forkExitSleeves.Length; i++)
            {
                Transform sleeve = CreateStoneMesh("Fork passage " + i, moduleMeshes[0]);
                sleeve.GetComponent<MeshRenderer>().sharedMaterials = corridorMaterials;
                sleeve.gameObject.SetActive(false);
                forkExitSleeves[i] = sleeve;
            }
            traps = new[]
            {
                CreateTrap("center_sand_perfect", "Collapsing sand bed", BuildSandTrap(), Vector3.zero,
                    Vector3.zero, Vector3.zero, GroundTrapRetreatDistance),
                CreateTrap("right_pillar_clutch", "Right hanging pillar", BuildHangingPillar(), new Vector3(0.65f, 1.43f, 0f),
                    Vector3.up * 0.95f, Vector3.up * 3.8f, 2.6f),
                CreateTrap("left_blade_offbeat", "Left wall blade", BuildWallBlade(-1f), new Vector3(-0.20f, 1.29f, 0f),
                    Vector3.left * 0.85f, Vector3.left * 3.8f, 2.6f, BuildBladeHousing(-1f)),
                CreateTrap("left_floor_perfect", "Center floor spikes", BuildFloorSpikes(), new Vector3(0f, 0.64f, 0f),
                    Vector3.down * 0.66f, Vector3.down * 0.72f, 2.6f, BuildSpikeHousing()),
                CreateTrap("center_gate_clutch", "Center pressure gate", BuildPressureGate(), new Vector3(0f, 1.38f, 0f),
                    Vector3.up * 2.70f, Vector3.up * 3.6f, 2.6f, BuildGateHousing()),
                CreateTrap("right_blade_offbeat", "Right wall blade", BuildWallBlade(1f), new Vector3(0.20f, 1.29f, 0f),
                    Vector3.right * 2.46f, Vector3.right * 3.8f, 2.6f, BuildBladeHousing(1f)),
                CreateTrap("center_weight_perfect", "Resonating weight plate", BuildWeightPlate(), new Vector3(0f, 0.59f, 0f),
                    Vector3.down * 0.58f, Vector3.down * 0.65f, 2.6f),
                CreateTrap("center_guard_clutch", "Center stone guardian", BuildStoneGuardian(0f), new Vector3(0f, 1.38f, 0f),
                    Vector3.up * 2.55f, Vector3.up * 3.6f, 2.6f, BuildGateHousing()),
                CreateTrap("center_falsebeat_offbeat", "Center offbeat steps", BuildFalsebeatSteps(), new Vector3(0f, 0.61f, 0f),
                    Vector3.down * 0.61f, Vector3.down * 0.65f, 2.6f)
            };
            courseTraps = new[]
            {
                CreateTrap(null, "Center raised stone", BuildRaisedStone(0f), new Vector3(0f, 0.54f, 0f),
                    Vector3.down * 0.48f, Vector3.down * 0.63f, 2.6f),
                CreateTrap(null, "Center overhead slab", BuildPressureGate(), new Vector3(0f, 1.38f, 0f),
                    Vector3.up * 2.7f, Vector3.up * 3.6f, 2.6f, BuildGateHousing()),
                CreateTrap(null, "Left wall spear", BuildWallBlade(-1f), new Vector3(-0.20f, 1.29f, 0f),
                    Vector3.left * 2.46f, Vector3.left * 3.8f, 2.6f, BuildBladeHousing(-1f)),
                CreateTrap(null, "Right wall spear", BuildWallBlade(1f), new Vector3(0.20f, 1.29f, 0f),
                    Vector3.right * 2.46f, Vector3.right * 3.8f, 2.6f, BuildBladeHousing(1f)),
                CreateTrap(null, "Left turn stone inlay", BuildTurnInlay(-1f), new Vector3(0f, 0.08f, 0f),
                    Vector3.zero, Vector3.zero, GroundTrapRetreatDistance),
                CreateTrap(null, "Right turn stone inlay", BuildTurnInlay(1f), new Vector3(0f, 0.08f, 0f),
                    Vector3.zero, Vector3.zero, GroundTrapRetreatDistance)
            };
            ContactShadow = Sprite.Create(contactShadowTexture, new Rect(0f, 0f, 32f, 32f), Vector2.one * 0.5f);
            ContactShadow.hideFlags = HideFlags.HideAndDontSave;
        }

        internal void Render(GreedLastRunSnapshot run, float roll, int width, int height,
            bool running, GreedLastAvoidanceType response, float responseProgress, float responseDirection, bool missed,
            float resultBlend = 0f)
        {
            RenderFrame(run, roll, width, height, running, response, responseProgress, responseDirection, missed,
                resultBlend, lobby: false);
        }

        internal void RenderLobby(int width, int height)
        {
            RenderFrame(default, 0f, width, height, false, GreedLastAvoidanceType.None, 0f, 0f, false, 0f, lobby: true);
        }

        private void RenderFrame(GreedLastRunSnapshot run, float roll, int width, int height, bool running,
            GreedLastAvoidanceType response, float responseProgress, float responseDirection, bool missed,
            float resultBlend, bool lobby)
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            float scale = Mathf.Min(1f, Mathf.Min(1600f / width, 900f / height));
            width = Mathf.Max(1, Mathf.RoundToInt(width * scale));
            height = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            bool targetChanged = target == null || target.width != width || target.height != height || !target.IsCreated();
            if (targetChanged)
            {
                ReleaseTarget();
                var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
                descriptor.msaaSamples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor));
                target = new RenderTexture(descriptor)
                {
                    name = "Greed corridor frame", hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
            }

            bool changedView = renderedLobby != lobby;
            float courseDistance = lobby ? 23.75f : Mathf.Max(0f, run.Distance);
            bool resetRoute = changedView || courseDistance < previousCourseDistance;
            if (resetRoute)
            {
                route.Clear();
                trackingTurn = false;
                ResetFork();
            }
            bool forkChanged = UpdateFork(run, courseDistance, lobby);
            float distance = courseDistance + forkDistanceOffset;
            if (RouteChoiceVisible || RouteTraversalActive)
                running = forkTravelDistance > renderedDistance;
            previousCourseDistance = courseDistance;
            bool routeChanged = UpdateRoute(run, distance) || forkChanged || resetRoute;
            bool resultSettled = resultBlend >= 1f;
            bool trapChanged = RefreshTraps(run, distance, changedView, resultSettled);
            if (resultSettled) responseProgress = 0f;
            float retrieval = run.Phase == GreedLastRunPhase.CoreRetrieve && run.StartCountdownActive
                ? 1f - Mathf.Clamp01(run.StartCountdownRemainingSeconds / GreedLastRunCore.StartCountdownSeconds) : -1f;
            bool freezeRunner = renderedDistance >= 0f && distance >= renderedDistance
                && (run.Paused || run.ResumeCountdownActive);
            bool poseChanged = runnerModel != null && !freezeRunner
                && (changedView || resultSettled && renderedResultBlend < 1f
                    || distance != renderedDistance || renderedRunning != running || renderedResponse != responseProgress);
            float nextFieldOfView = Mathf.MoveTowards(camera.fieldOfView, RouteChoiceVisible ? 62f : 52f,
                40f * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            if (!targetChanged && !changedView && distance == renderedDistance && roll == renderedRoll
                && nextFieldOfView == camera.fieldOfView
                && resultBlend == renderedResultBlend
                && !trapChanged && !routeChanged && !poseChanged && renderedRetrieval == retrieval) return;
            int newFirst = Mathf.FloorToInt((distance - CameraFollowDistance) / ModuleLength) - 1;
            if (newFirst != firstModule || routeChanged || changedView)
            {
                route.ForgetBefore(newFirst * ModuleLength);
                for (int i = 0; i < modules.Length; i++) PlaceModule(i, newFirst + i);
                firstModule = newFirst;
            }

            float compositionBlend = lobby ? 1f : resultBlend;
            float followDistance = Mathf.Lerp(CameraFollowDistance, 3.95f, compositionBlend);
            Vector3 eye = route.Sample(distance - followDistance).Position;
            RunRoute.Pose runner = route.Sample(distance);
            bool retrieving = retrieval >= 0f && retrieval < 0.94f;
            if (resonanceCore.gameObject.activeSelf != retrieving) resonanceCore.gameObject.SetActive(retrieving);
            if (retrieving)
            {
                float draw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.94f, retrieval));
                Vector3 offset = new Vector3(0f, Mathf.Lerp(1.38f, 1.23f, draw), Mathf.Lerp(4.1f, 0.12f, draw));
                resonanceCore.SetLocalPositionAndRotation(runner.Position + runner.Rotation * offset,
                    runner.Rotation * Quaternion.Euler(0f, 18f + retrieval * 158f, retrieval * 21f));
                resonanceCore.localScale = Vector3.one * Mathf.Lerp(1.28f, 0.06f, draw * draw);
                SetStonePosition(resonanceCore, distance + offset.z);
            }
            if (poseChanged)
            {
                runnerModel.Pose(runner.Position, runner.Rotation, distance, running, response, responseProgress, responseDirection, missed);
                renderedRunning = running;
                renderedResponse = responseProgress;
            }
            RunnerHeading = Mathf.DeltaAngle(0f, runner.Rotation.eulerAngles.y);
            Vector3 ahead = route.Sample(distance + 1.6f).Position;
            Quaternion view = Quaternion.LookRotation(ahead - eye);
            camera.fieldOfView = nextFieldOfView;
            Vector3 composeOffset = view * Vector3.left * (compositionBlend * Mathf.Min(1.3f, camera.aspect * 0.82f));
            camera.transform.localPosition = eye + Vector3.up * CameraHeight + composeOffset;
            camera.transform.localRotation = view * Quaternion.Euler(6.7f, 0f, -roll);
            RunnerGroundViewport = camera.WorldToViewportPoint(stage.transform.TransformPoint(runner.Position));
            // Use the course clock so the flames freeze and resume with the run.
            if (fire != null) fire.SetFloat(FireTravelProperty, distance);
            camera.Render();
            renderedDistance = distance;
            renderedRoll = roll;
            renderedRetrieval = retrieval;
            renderedResultBlend = resultBlend;
            renderedLobby = lobby;
        }

        private bool UpdateRoute(GreedLastRunSnapshot run, float distance)
        {
            bool isTurn = run.ActivePattern && GreedLastRunCore.IsRotationPattern(run.Pattern);
            bool sameTurn = isTurn && trackingTurn && turnPatternId == run.Pattern.PatternId;
            bool rewound = sameTurn && run.ElapsedSeconds + 0.05f < turnElapsed;
            bool resumedTurn = rewound && turnWasPaused && !run.Paused;
            bool routeChanged = false;
            if (isTurn && (!sameTurn || rewound))
            {
                float contact = distance - run.CoreDeltaSeconds * GreedLastRunCore.RunSpeedMetersPerSecond;
                float direction = run.Pattern.Channel == GreedLastRunChannel.Left ? -1f : 1f;
                if (resumedTurn)
                {
                    // Shift an upcoming turn to the replayed judgement. A bend already underfoot must stay put.
                    routeChanged = route.MoveUpcomingBend(distance, contact, direction);
                }
                else
                {
                    route.AddBend(contact, direction);
                    routeChanged = true;
                }
            }
            trackingTurn = isTurn;
            turnWasPaused = isTurn && run.Paused;
            turnPatternId = isTurn ? run.Pattern.PatternId : null;
            turnElapsed = run.ElapsedSeconds;
            return routeChanged;
        }

        private void ResetFork()
        {
            forkModule = int.MinValue;
            forkChapter = 0;
            forkExit = -1;
            forkDistanceOffset = 0f;
            forkTravelDistance = 0f;
            RouteChoiceVisible = RouteTraversalActive = false;
            foreach (Transform sleeve in forkExitSleeves)
                sleeve.gameObject.SetActive(false);
        }

        private bool UpdateFork(GreedLastRunSnapshot run, float courseDistance, bool lobby)
        {
            if (lobby) return false;
            bool changed = false;
            bool choosing = run.ChoiceActive && run.ChoiceKind == GreedLastChoiceKind.Node;
            if (choosing && (forkModule == int.MinValue || forkChapter != run.ChapterIndex))
            {
                forkModule = Mathf.CeilToInt((courseDistance + forkDistanceOffset + 1f) / ModuleLength);
                forkChapter = run.ChapterIndex;
                forkExit = -1;
                forkTravelDistance = courseDistance + forkDistanceOffset;
                changed = true;
            }
            if (RouteChoiceVisible && !choosing && run.ChoiceActive && run.ChoiceKind == GreedLastChoiceKind.Gift)
            {
                forkExit = run.ActiveRouteProfile == "안정 루트" ? 0 : run.ActiveRouteProfile == "압박 루트" ? 2 : 1;
                route.AddFork(forkModule * ModuleLength, ForkExitX(forkExit));
                RouteTraversalActive = true;
                changed = true;
            }
            RouteChoiceVisible = choosing;
            if (choosing || RouteTraversalActive)
            {
                float forkStart = forkModule * ModuleLength;
                float destination = choosing ? Mathf.Max(forkTravelDistance, forkStart - 1.5f) : forkStart + ModuleLength + 1.5f;
                forkTravelDistance = Mathf.MoveTowards(forkTravelDistance, destination,
                    ForkTravelSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
                forkDistanceOffset = forkTravelDistance - courseDistance;
                if (!choosing && forkTravelDistance >= destination)
                {
                    RouteTraversalActive = false;
                    changed = true;
                }
                UpdateForkPassages();
            }
            else if (forkModule != int.MinValue && courseDistance + forkDistanceOffset >= (forkModule + 2) * ModuleLength
                && (forkExitSleeves[0].gameObject.activeSelf || forkExitSleeves[1].gameObject.activeSelf || forkExitSleeves[2].gameObject.activeSelf))
            {
                foreach (Transform sleeve in forkExitSleeves) sleeve.gameObject.SetActive(false);
                changed = true;
            }
            return changed;
        }

        private void UpdateForkPassages()
        {
            float forkStart = forkModule * ModuleLength;
            RunRoute.Pose entry = route.Sample(forkStart);
            int connectedExit = forkExit >= 0 ? forkExit : 1;
            for (int i = 0; i < forkExitSleeves.Length; i++)
            {
                Transform passage = forkExitSleeves[i];
                passage.gameObject.SetActive(i != connectedExit);
                passage.SetLocalPositionAndRotation(entry.Position + entry.Rotation
                    * new Vector3(ForkExitX(i), 0f, ModuleLength), entry.Rotation);
                SetStonePosition(passage, forkStart + ModuleLength);
            }
        }

        internal bool TryGetForkExitViewport(int index, out Vector3 viewport)
        {
            viewport = Vector3.zero;
            if (!RouteChoiceVisible || index < 0 || index >= forkExitSleeves.Length) return false;
            RunRoute.Pose entry = route.Sample(forkModule * ModuleLength);
            Vector3 sign = entry.Position + entry.Rotation * new Vector3(ForkExitX(index), 2.45f, ModuleLength);
            viewport = camera.WorldToViewportPoint(stage.transform.TransformPoint(sign));
            return viewport.z > 0f;
        }

        private static float ForkExitX(int index) => (index - 1) * ForkExitSpacing;

        private void PlaceModule(int index, int moduleIndex)
        {
            float distance = moduleIndex * ModuleLength;
            int bay = SelectBay(moduleIndex);
            Mesh moduleMesh = moduleMeshes[bay];
            Transform module = modules[index];
            RunRoute.Pose origin = route.Sample(distance);
            module.SetLocalPositionAndRotation(origin.Position, origin.Rotation);
            SetStonePosition(module, distance);
            MeshFilter filter = module.GetComponent<MeshFilter>();
            if (moduleIndex == forkModule)
            {
                filter.sharedMesh = forkMesh;
                return;
            }
            if (!route.HasBend(distance, distance + ModuleLength))
            {
                filter.sharedMesh = moduleMesh;
                return;
            }

            Mesh curved = curvedMeshes[index, bay];
            if (curved == null)
            {
                curved = UnityEngine.Object.Instantiate(moduleMesh);
                curved.name = "Greed curved corridor";
                curved.MarkDynamic();
                curvedMeshes[index, bay] = curved;
            }
            routeSections.Clear();
            Quaternion toLocal = Quaternion.Inverse(origin.Rotation);
            Vector3[] sourceVertices = moduleVertices[bay];
            Vector3[] bentVertices = curvedVertices[bay];
            for (int i = 0; i < sourceVertices.Length; i++)
            {
                Vector3 vertex = sourceVertices[i];
                if (!routeSections.TryGetValue(vertex.z, out RunRoute.Pose section))
                {
                    section = route.Sample(distance + vertex.z);
                    routeSections.Add(vertex.z, section);
                }
                Vector3 edge = section.Position + section.Rotation * new Vector3(vertex.x, vertex.y, 0f);
                bentVertices[i] = toLocal * (edge - origin.Position);
            }
            curved.vertices = bentVertices;
            curved.RecalculateBounds();
            filter.sharedMesh = curved;
        }

        private static int SelectBay(int moduleIndex)
        {
            // Place landmarks by travel distance so turning, pausing and replaying never swaps visible geometry.
            const int routeBays = 36;
            int section = (moduleIndex % routeBays + routeBays) % routeBays;
            if (section >= 2 && section <= 5) return section - 1;
            if (section == 11 || section == 17) return OfferingPortalBay;
            if (section > 11 && section < 17) return OfferingHallBay;
            if (section == 24 || section == 31) return CorePortalBay;
            if (section > 24 && section < 31) return CoreHallBay;
            return 0;
        }

        private bool RefreshTraps(GreedLastRunSnapshot run, float distance, bool resetStage, bool resultSettled)
        {
            WorldTrap selected = !resultSettled && run.ActivePattern ? SelectTrap(run) : null;
            bool clearPassedTraps = resetStage || resultSettled || distance < renderedDistance || run.ChoiceActive || run.StartCountdownActive;
            return RefreshTrapSet(traps, selected, run, distance, clearPassedTraps)
                | RefreshTrapSet(courseTraps, selected, run, distance, clearPassedTraps);
        }

        private WorldTrap SelectTrap(GreedLastRunSnapshot run)
        {
            GreedLastPatternModel pattern = run.Pattern;
            foreach (WorldTrap trap in traps)
            {
                if (trap.MatchesTemplate(pattern.PatternId)) return trap;
            }
            bool right = pattern.Channel == GreedLastRunChannel.Right;
            if (GreedLastRunCore.IsRotationPattern(pattern)) return courseTraps[right ? 5 : 4];
            switch (pattern.AvoidanceType)
            {
                case GreedLastAvoidanceType.Jump: return courseTraps[0];
                case GreedLastAvoidanceType.Slide: return courseTraps[1];
                case GreedLastAvoidanceType.Twist: return courseTraps[right ? 3 : 2];
                default: return null;
            }
        }

        private bool RefreshTrapSet(WorldTrap[] set, WorldTrap selected, GreedLastRunSnapshot run, float distance, bool clearPassedTraps)
        {
            bool changed = false;
            foreach (WorldTrap trap in set)
            {
                bool wasVisible = trap.Root.gameObject.activeSelf;
                if (clearPassedTraps)
                {
                    trap.Root.gameObject.SetActive(false);
                    trap.Tracking = false;
                }
                bool active = trap == selected;
                bool spawned = active && (!trap.Tracking || run.ElapsedSeconds + 0.05f < trap.Elapsed
                    || trap.PatternId != run.Pattern.PatternId);
                if (spawned)
                {
                    // Place the object at the existing rhythm judgement, on the same route as the runner.
                    trap.PatternId = run.Pattern.PatternId;
                    trap.Distance = distance - run.CoreDeltaSeconds * GreedLastRunCore.RunSpeedMetersPerSecond;
                    trap.Anchor = route.Sample(trap.Distance);
                    if (trap.Housing != null) SetStonePosition(trap.Housing, trap.Distance);
                    trap.Root.gameObject.SetActive(true);
                    changed = true;
                }
                trap.Tracking = active;
                trap.Elapsed = run.ElapsedSeconds;
                float passed = distance - trap.Distance;
                if (passed > trap.RetreatDistance)
                    trap.Root.gameObject.SetActive(false);
                if (trap.Root.gameObject.activeSelf)
                {
                    trap.Place(passed);
                    float warning = active
                        ? Mathf.Clamp01(1f - Mathf.Abs(run.CoreDeltaSeconds) / Mathf.Max(0.01f, run.Pattern.GoodWindowSeconds))
                        : 0f;
                    float telegraph = active && run.CoreDeltaSeconds < -0.07f
                        ? Mathf.Lerp(0.28f, 0.95f, Mathf.InverseLerp(-1.18f, -0.25f, run.CoreDeltaSeconds))
                            * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.07f, -0.23f, run.CoreDeltaSeconds))
                        : 0f;
                    if (spawned || trap.Warning != warning || trap.Telegraph != telegraph)
                    {
                        changed = true;
                        trap.Warning = warning;
                        trap.Telegraph = telegraph;
                        SetStonePosition(trap.Moving, trap.Distance, warning, trap.Mark == null ? telegraph : 0f);
                        if (trap.Mark != null)
                        {
                            trap.Mark.gameObject.SetActive(telegraph > 0f);
                            SetStonePosition(trap.Mark, trap.Distance, telegraph: telegraph);
                        }
                    }
                }
                changed |= wasVisible != trap.Root.gameObject.activeSelf;
            }
            return changed;
        }

        internal bool TryGetTrapProjection(string patternId, out float distance, out Vector3 viewport)
        {
            return TryGetTrapProjection(traps, patternId, out distance, out viewport)
                || TryGetTrapProjection(courseTraps, patternId, out distance, out viewport);
        }

        internal bool IsTrapTelegraphVisible(string patternId)
        {
            foreach (WorldTrap trap in traps)
                if (trap.Tracking && trap.PatternId == patternId && trap.Telegraph > 0f) return true;
            foreach (WorldTrap trap in courseTraps)
                if (trap.Tracking && trap.PatternId == patternId && trap.Telegraph > 0f) return true;
            return false;
        }

        private bool TryGetTrapProjection(WorldTrap[] set, string patternId, out float distance, out Vector3 viewport)
        {
            foreach (WorldTrap trap in set)
            {
                if (patternId == null || !trap.Root.gameObject.activeSelf
                    || (patternId != trap.PatternId && patternId != trap.Template)) continue;
                distance = trap.Distance - forkDistanceOffset;
                viewport = camera.WorldToViewportPoint(trap.Moving.TransformPoint(trap.FeaturePoint));
                return true;
            }
            distance = 0f;
            viewport = Vector3.zero;
            return false;
        }

        private WorldTrap CreateTrap(string pattern, string name, Mesh mesh, Vector3 featurePoint,
            Vector3 approachOffset, Vector3 retreatOffset, float retreatDistance, Mesh housing = null)
        {
            var root = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = CorridorLayer }.transform;
            root.SetParent(stage.transform, false);
            root.gameObject.SetActive(false);
            Transform moving = CreateStoneMesh("Mechanism", mesh);
            moving.SetParent(root, false);
            Transform frame = null;
            if (housing != null)
            {
                frame = CreateStoneMesh("Housing", housing);
                frame.SetParent(root, false);
            }
            Transform mark = null;
            if (approachOffset != Vector3.zero || featurePoint.y < 0.05f)
            {
                mark = CreateStoneMesh("Carved warning mark", warningMarkMesh);
                mark.SetParent(root, false);
                if (approachOffset.x != 0f)
                {
                    float side = Mathf.Sign(approachOffset.x);
                    mark.SetLocalPositionAndRotation(new Vector3(side * 2.90f, 1.30f, -0.30f), Quaternion.Euler(0f, 0f, side * 90f));
                }
                else if (approachOffset.y > 0f)
                    mark.SetLocalPositionAndRotation(new Vector3(featurePoint.x, 4.14f, -0.42f), Quaternion.Euler(180f, 0f, 0f));
                else
                    mark.localPosition = new Vector3(featurePoint.x, 0.019f, -0.96f);
                mark.gameObject.SetActive(false);
            }
            return new WorldTrap(pattern, root, moving, frame, mark, featurePoint, approachOffset, retreatOffset, retreatDistance);
        }

        private sealed class WorldTrap
        {
            internal readonly string Template;
            internal string PatternId;
            private readonly Vector3 approachOffset;
            private readonly Vector3 retreatOffset;
            internal readonly Transform Root;
            internal readonly Transform Moving;
            internal readonly Transform Housing;
            internal readonly Transform Mark;
            internal readonly Vector3 FeaturePoint;
            internal readonly float RetreatDistance;
            internal RunRoute.Pose Anchor;
            internal bool Tracking;
            internal float Elapsed, Distance, Warning, Telegraph;

            internal WorldTrap(string pattern, Transform root, Transform moving, Transform housing, Transform mark, Vector3 featurePoint,
                Vector3 approachOffset, Vector3 retreatOffset, float retreatDistance)
            {
                Template = pattern;
                Root = root;
                Moving = moving;
                Housing = housing;
                Mark = mark;
                FeaturePoint = featurePoint;
                this.approachOffset = approachOffset;
                this.retreatOffset = retreatOffset;
                RetreatDistance = retreatDistance;
            }

            internal bool MatchesTemplate(string patternId) => patternId != null && Template != null
                && patternId.StartsWith(Template, StringComparison.Ordinal);

            internal void Place(float passed)
            {
                float approach = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-4.4f, -0.2f, passed));
                float retreat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, RetreatDistance, passed));
                Vector3 offset = approachOffset * approach + retreatOffset * retreat;
                Root.SetLocalPositionAndRotation(Anchor.Position, Anchor.Rotation);
                Moving.localPosition = offset;
            }
        }

        private void SetStonePosition(Transform piece, float distance, float warning = 0f, float telegraph = 0f)
        {
            stonePosition.SetFloat(ModuleDistanceProperty, distance);
            stonePosition.SetFloat(TrapWarningProperty, warning);
            stonePosition.SetFloat(TrapTelegraphProperty, telegraph);
            piece.GetComponent<MeshRenderer>().SetPropertyBlock(stonePosition);
        }

        private Transform CreateStoneMesh(string name, Mesh mesh)
        {
            var piece = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = CorridorLayer };
            piece.transform.SetParent(stage.transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = stone;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return piece.transform;
        }

        public void Dispose()
        {
            ReleaseTarget();
            runnerModel?.Dispose();
            UnityEngine.Object.Destroy(stone);
            if (fire != null) UnityEngine.Object.Destroy(fire);
            foreach (Mesh mesh in moduleMeshes) UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(forkMesh);
            UnityEngine.Object.Destroy(resonanceMesh);
            UnityEngine.Object.Destroy(warningMarkMesh);
            foreach (Mesh mesh in curvedMeshes)
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            DestroyTrapMeshes(traps);
            DestroyTrapMeshes(courseTraps);
            UnityEngine.Object.Destroy(ContactShadow);
            UnityEngine.Object.Destroy(contactShadowTexture);
            UnityEngine.Object.Destroy(stage);
        }

        private static void DestroyTrapMeshes(WorldTrap[] set)
        {
            foreach (WorldTrap trap in set)
            {
                UnityEngine.Object.Destroy(trap.Moving.GetComponent<MeshFilter>().sharedMesh);
                if (trap.Housing != null) UnityEngine.Object.Destroy(trap.Housing.GetComponent<MeshFilter>().sharedMesh);
            }
        }

        private void ReleaseTarget()
        {
            if (target == null) return;
            camera.targetTexture = null;
            target.Release();
            UnityEngine.Object.Destroy(target);
            target = null;
        }

        private static Mesh BuildForkRoom(bool hasFire)
        {
            var mesh = new StoneGeometry();
            Color32 stone = new Color32(161, 128, 103, 255);
            Color32 trim = new Color32(182, 130, 76, 255);
            Color32 inlay = new Color32(35, 84, 86, 255);
            for (int row = 0; row < 8; row++)
            {
                float startWidth = Mathf.Lerp(3.94f, ForkExitSpacing + 3.94f, row / ModuleLength);
                float halfWidth = Mathf.Lerp(3.94f, ForkExitSpacing + 3.94f, (row + 1f) / ModuleLength);
                float z = row + 0.5f;
                mesh.Box(new Vector3(0f, -0.14f, z), new Vector3(halfWidth * 2f, 0.26f, 1.03f), stone);
                mesh.Box(new Vector3(0f, 5.4f, z), new Vector3(halfWidth * 2f, 0.32f, 1.03f), Shade(stone, 0.66f));
                for (int side = -1; side <= 1; side += 2)
                    mesh.ForkWall(startWidth, halfWidth, row, side, Shade(stone, 0.75f));
                for (int i = 0; i < 3; i++)
                {
                    float p = Mathf.SmoothStep(0f, 1f, z / ModuleLength);
                    float x = ForkExitX(i) * p;
                    mesh.Box(new Vector3(x, 0.006f, z), new Vector3(1.30f, 0.018f, 0.86f), Shade(stone, 1.08f));
                    mesh.Box(new Vector3(x, 0.021f, z), new Vector3(0.13f, 0.018f, 0.84f), inlay);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                float x = ForkExitX(i);
                for (int side = -1; side <= 1; side += 2)
                {
                    mesh.Box(new Vector3(x + side * 3.65f, 2.5f, 7.73f), new Vector3(0.67f, 5.0f, 0.88f), stone);
                    mesh.Box(new Vector3(x + side * 3.65f, 1.75f, 7.24f), new Vector3(0.32f, 1.75f, 0.15f), inlay);
                }
                mesh.Box(new Vector3(x, 4.85f, 7.77f), new Vector3(7.85f, 0.77f, 0.88f), trim);
                mesh.Box(new Vector3(x, 0.013f, 7.8f), new Vector3(6.55f, 0.045f, 0.38f), trim);
                Vector3 sconce = new Vector3(x - 3.05f, 2.46f, 7.08f);
                mesh.Box(sconce - Vector3.up * 0.05f, new Vector3(0.49f, 0.13f, 0.68f), trim);
                mesh.Brazier(sconce, Shade(trim, 0.75f), trim);
                if (hasFire) mesh.Torch(sconce + Vector3.up * 0.35f);
            }
            Mesh room = mesh.Finish();
            room.name = "Greed fork room";
            return room;
        }

        private static Mesh BuildModule(bool hasFire, int bay)
        {
            bool entranceGallery = bay >= 1 && bay <= 4;
            bool offering = bay == OfferingPortalBay || bay == OfferingHallBay;
            bool core = bay == CorePortalBay || bay == CoreHallBay;
            bool gallery = entranceGallery || offering;
            var mesh = new StoneGeometry();
            var random = new System.Random(731 + bay * 19);
            var stone = offering ? new Color32(169, 145, 121, 255)
                : core ? new Color32(136, 124, 113, 255) : new Color32(162, 126, 100, 255);
            var sandstone = offering ? new Color32(194, 164, 135, 255)
                : core ? new Color32(168, 150, 133, 255) : new Color32(188, 151, 120, 255);
            var bronze = new Color32(162, 113, 62, 255);
            var glazedStone = offering ? new Color32(36, 73, 92, 255)
                : core ? new Color32(53, 63, 83, 255) : new Color32(39, 72, 76, 255);
            float ceiling = gallery ? 6.44f : 5.22f;
            for (int row = 0; row < 8; row++)
            {
                mesh.Box(new Vector3(0f, -0.17f, row + 0.5f), new Vector3(7.8f, 0.28f, 1f), Shade(sandstone, 0.62f));
                if (gallery) mesh.VaultRoof(row, ceiling, sandstone);
                else mesh.Box(new Vector3(0f, ceiling, row + 0.5f), new Vector3(8f, 0.34f, 1f), Shade(stone, 0.68f));
            }

            float rowStart = 0f;
            while (rowStart < ModuleLength - 0.02f)
            {
                float rowEnd = Mathf.Min(ModuleLength, rowStart + 0.77f + (float)random.NextDouble() * 0.79f);
                if (ModuleLength - rowEnd < 0.48f) rowEnd = ModuleLength;
                float left = -3.77f;
                while (left < 3.75f)
                {
                    float right = Mathf.Min(3.77f, left + 0.85f + (float)random.NextDouble() * 0.98f);
                    if (3.77f - right < 0.26f) right = 3.77f;
                    float x = (left + right) * 0.5f;
                    Color32 color = Mathf.Abs(x) > 2.65f ? stone : sandstone;
                    float gap = 0.006f + (float)random.NextDouble() * 0.006f;
                    float wear = 0.012f + (float)random.NextDouble() * 0.024f;
                    mesh.PavingStone(new Vector3(x, 0f, (rowStart + rowEnd) * 0.5f), right - left - gap, rowEnd - rowStart - gap,
                        Shade(color, 0.89f + (float)random.NextDouble() * 0.19f), wear);
                    left = right;
                }
                rowStart = rowEnd;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < 8; row++)
                {
                    mesh.Box(new Vector3(side * 3.94f, ceiling * 0.5f, row + 0.5f),
                        new Vector3(0.24f, ceiling + 0.12f, 1f), Shade(stone, 0.55f));
                    mesh.Box(new Vector3(side * 3.70f, 0.92f, row + 0.5f), new Vector3(0.19f, 0.22f, 1f), glazedStone);
                    mesh.Box(new Vector3(side * 3.68f, 1.06f, row + 0.5f), new Vector3(0.19f, 0.06f, 1f), Shade(bronze, 0.78f));
                }
                for (int height = 0; height < (gallery ? 8 : 6); height++)
                for (int block = -1; block < 4; block++)
                {
                    float offset = height % 2 == 0 ? 0f : 0.93f;
                    float start = Mathf.Max(0f, block * 2f + offset);
                    float end = Mathf.Min(ModuleLength, (block + 1) * 2f + offset);
                    if (end <= start) continue;
                    float heightOffset = 0.44f + height * 0.83f;
                    mesh.Box(new Vector3(side * 3.82f, heightOffset, (start + end) * 0.5f),
                        new Vector3(0.25f, 0.817f, end - start - 0.013f),
                        Shade(stone, 0.87f + (float)random.NextDouble() * 0.21f));
                }

                foreach (float z in new[] { 1f, 5f })
                {
                    if ((offering || core) && z != (side < 0 ? 1f : 5f)) continue;
                    float x = side * 3.56f;
                    float pillarWidth = z == 1f ? 1.12f : 0.60f;
                    float capital = ceiling - 0.45f;
                    mesh.Pylon(new Vector3(x, 0.28f, z), capital - 0.24f,
                        new Vector2(0.78f, pillarWidth + 0.14f), new Vector2(0.49f, pillarWidth - 0.07f), stone);
                    mesh.Box(new Vector3(x, 0.18f, z), new Vector3(0.92f, 0.36f, pillarWidth + 0.25f), sandstone);
                    mesh.Box(new Vector3(x, 0.47f, z), new Vector3(0.82f, 0.14f, pillarWidth + 0.14f), glazedStone);
                    mesh.Box(new Vector3(x, capital, z), new Vector3(0.84f, 0.40f, pillarWidth + 0.20f), sandstone);
                    mesh.Box(new Vector3(x, capital - 0.22f, z), new Vector3(0.70f, 0.14f, pillarWidth + 0.13f), glazedStone);
                    mesh.Box(new Vector3(x, capital - 0.31f, z), new Vector3(0.63f, 0.05f, pillarWidth + 0.07f), bronze);
                    if (!gallery || z == (side < 0 ? 1f : 5f))
                    {
                        BuildWallBrazier(mesh, side, z, bronze, gallery);
                        if (hasFire) mesh.Torch(new Vector3(side * 3.04f, 2.97f, z - 0.08f));
                    }
                }
                if (entranceGallery)
                {
                    BuildWallRelief(mesh, side, side < 0 ? 3.23f : 6.63f, sandstone, glazedStone, bronze);
                    BuildPillarInlay(mesh, side, 1f, glazedStone, bronze);
                }
                else if (offering)
                {
                    BuildWallRelief(mesh, side, side < 0 ? 4.55f : 2.60f, sandstone, glazedStone, bronze);
                    BuildPillarInlay(mesh, side, side < 0 ? 1f : 5f, glazedStone, bronze);
                }
                else if (core)
                {
                    // The blade housings occupy the lower wall. Give them clear space beneath the carved panels.
                    BuildWallRelief(mesh, side, side < 0 ? 4.84f : 2.54f, sandstone, glazedStone, bronze);
                    mesh.Box(new Vector3(side * 3.74f, 4.73f, 4f), new Vector3(0.27f, 0.16f, ModuleLength), Shade(bronze, 0.84f));
                }
            }
            if (!gallery && !core)
            {
                mesh.Box(new Vector3(0f, ceiling - 0.28f, 1f), new Vector3(7.8f, 0.50f, 1.14f), Shade(stone, 0.83f));
                for (int side = -1; side <= 1; side += 2)
                {
                    mesh.Box(new Vector3(side * 2.90f, ceiling - 0.52f, 1f), new Vector3(1.28f, 0.21f, 1.04f), sandstone);
                    mesh.Box(new Vector3(side * 3.20f, ceiling - 0.67f, 1f), new Vector3(0.74f, 0.14f, 1.01f), Shade(sandstone, 0.83f));
                }
            }
            if (bay == 1) mesh.VaultEnd(0f, ceiling, stone);
            if (bay == 2) BuildSeatedGuardian(mesh, 1, 6.36f, sandstone, bronze);
            if (bay == 3) BuildSeatedGuardian(mesh, -1, 4.42f, sandstone, bronze);
            if (bay == 4)
            {
                BuildSanctuaryDoorway(mesh, sandstone, glazedStone, bronze);
                mesh.VaultEnd(ModuleLength, ceiling, stone);
            }
            if (bay == OfferingPortalBay)
            {
                mesh.VaultEnd(0f, ceiling, stone);
                mesh.VaultEnd(ModuleLength, ceiling, stone);
                BuildOfferingPortal(mesh, sandstone, glazedStone, bronze);
            }
            if (bay == CorePortalBay) BuildCorePortal(mesh, stone, glazedStone, bronze);
            return mesh.Finish();
        }

        private static void BuildOfferingPortal(StoneGeometry mesh, Color32 sandstone, Color32 glaze, Color32 bronze)
        {
            const float z = 4.4f;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 3.15f;
                mesh.Pylon(new Vector3(x, 0.22f, z), 4.94f, new Vector2(0.93f, 0.96f), new Vector2(0.72f, 0.66f), sandstone);
                mesh.Box(new Vector3(x, 0.17f, z), new Vector3(1.05f, 0.34f, 1.06f), Shade(sandstone, 0.82f));
                mesh.Box(new Vector3(x, 4.92f, z), new Vector3(1.09f, 0.27f, 0.93f), glaze);
            }
            mesh.Box(new Vector3(0f, 5.15f, z), new Vector3(7.3f, 0.43f, 0.83f), sandstone);
            mesh.Box(new Vector3(0f, 5.22f, z - 0.44f), new Vector3(6.61f, 0.23f, 0.05f), glaze);
            for (int group = -3; group <= 3; group++)
            {
                float x = group * 0.84f;
                var foot = new Vector3(x, 5.12f, z - 0.477f);
                mesh.LinkStrand(foot - Vector3.right * 0.12f, foot + new Vector3(-0.21f, 0.17f, 0f), bronze, 0.014f);
                mesh.LinkStrand(foot + Vector3.right * 0.12f, foot + new Vector3(0.21f, 0.17f, 0f), bronze, 0.014f);
                mesh.LinkStrand(foot, foot + Vector3.up * 0.18f, bronze, 0.012f);
            }
        }

        private static void BuildCorePortal(StoneGeometry mesh, Color32 stone, Color32 glaze, Color32 bronze)
        {
            const float z = 4.1f;
            Color32 darkStone = Shade(stone, 0.76f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 3.19f;
                mesh.Pylon(new Vector3(x, 0.2f, z), 4.30f, new Vector2(0.89f, 1.17f), new Vector2(0.73f, 0.86f), darkStone);
                mesh.Box(new Vector3(x, 0.18f, z), new Vector3(1.02f, 0.36f, 1.22f), Shade(stone, 0.92f));
                mesh.Box(new Vector3(x, 3.03f, z - 0.48f), new Vector3(0.42f, 1.57f, 0.08f), glaze);
                mesh.Box(new Vector3(x, 3.04f, z - 0.533f), new Vector3(0.042f, 1.42f, 0.035f), bronze, metal: true);
            }
            mesh.Box(new Vector3(0f, 4.64f, z), new Vector3(7.47f, 0.64f, 0.97f), darkStone);
            mesh.Box(new Vector3(0f, 4.54f, z - 0.52f), new Vector3(6.43f, 0.05f, 0.052f), bronze, metal: true);
            mesh.Box(new Vector3(0f, 4.84f, z - 0.52f), new Vector3(6.43f, 0.05f, 0.052f), bronze, metal: true);
            mesh.SculptedOval(new Vector3(0f, 4.69f, z - 0.60f), new Vector3(0.22f, 0.188f, 0.065f), bronze, metal: true);
            mesh.SculptedOval(new Vector3(0f, 4.69f, z - 0.657f), new Vector3(0.116f, 0.108f, 0.036f), glaze);
        }

        private static void BuildPillarInlay(StoneGeometry mesh, int side, float z, Color32 glaze, Color32 bronze)
        {
            float x = side * 3.18f;
            mesh.Box(new Vector3(side * 3.214f, 3.44f, z), new Vector3(0.045f, 1.94f, 0.52f), Shade(glaze, 0.85f));
            for (int edge = -1; edge <= 1; edge += 2)
                mesh.Box(new Vector3(side * 3.185f, 3.44f, z + edge * 0.252f),
                    new Vector3(0.021f, 1.94f, 0.027f), Shade(bronze, 0.93f), metal: true);
            for (int row = 0; row < 3; row++)
            {
                Vector3 bottom = new Vector3(side * 3.169f, 2.71f + row * 0.46f, z);
                Vector3 tip = bottom + Vector3.up * 0.31f;
                mesh.LinkStrand(bottom - Vector3.forward * 0.16f, tip, Shade(bronze, 1.04f), 0.011f);
                mesh.LinkStrand(bottom + Vector3.forward * 0.16f, tip, Shade(bronze, 1.04f), 0.011f);
            }
            mesh.Box(new Vector3(x, 1.03f, z), new Vector3(0.09f, 0.43f, 0.96f), glaze);
            for (int edge = -1; edge <= 1; edge += 2)
                mesh.Box(new Vector3(side * 3.127f, 1.03f + edge * 0.205f, z),
                    new Vector3(0.022f, 0.034f, 0.96f), bronze, metal: true);
            for (int marker = -2; marker <= 2; marker++)
            {
                float markZ = z + marker * 0.18f;
                var bottom = new Vector3(side * 3.122f, 0.91f, markZ);
                var top = new Vector3(side * 3.122f, 1.15f, markZ);
                mesh.LinkStrand(bottom - Vector3.forward * 0.07f, top, bronze, 0.010f);
                mesh.LinkStrand(bottom + Vector3.forward * 0.07f, top, bronze, 0.010f);
            }
        }

        private static void BuildSeatedGuardian(StoneGeometry mesh, int side, float depth, Color32 stone, Color32 bronze)
        {
            var dark = new Color32(48, 47, 45, 255);
            var trim = Shade(bronze, 0.84f);
            float x = side * 3.10f;
            Vector3 footing = new Vector3(x, 0f, depth);
            mesh.Box(footing + Vector3.up * 0.21f, new Vector3(1.12f, 0.42f, 1.44f), stone);
            mesh.Box(footing + Vector3.up * 0.44f, new Vector3(1.00f, 0.11f, 1.31f), Shade(stone, 1.04f));
            mesh.Box(footing + Vector3.up * 0.35f, new Vector3(1.13f, 0.074f, 1.44f), new Color32(33, 58, 60, 255));
            // The plinth and limbs stay beside the run lane. The muzzle faces the entrance.
            mesh.Box(footing + new Vector3(0f, 0.72f, 0.15f), new Vector3(0.73f, 0.50f, 0.73f), Shade(dark, 0.90f));
            mesh.SculptedOval(footing + new Vector3(0f, 1.17f, 0.10f), new Vector3(0.30f, 0.44f, 0.23f), dark);
            mesh.SculptedOval(footing + new Vector3(0f, 1.52f, 0.093f), new Vector3(0.16f, 0.25f, 0.15f), dark);
            mesh.SculptedOval(footing + new Vector3(0f, 1.68f, 0.08f), new Vector3(0.24f, 0.087f, 0.17f), trim, metal: true);
            mesh.SculptedOval(footing + new Vector3(0f, 1.81f, 0.065f), new Vector3(0.18f, 0.18f, 0.18f), dark);
            mesh.SculptedOval(footing + new Vector3(-side * 0.035f, 1.75f, -0.12f), new Vector3(0.125f, 0.080f, 0.215f), dark);
            mesh.SculptedOval(footing + new Vector3(-side * 0.046f, 1.77f, -0.31f), new Vector3(0.073f, 0.054f, 0.045f), Shade(dark, 0.72f));
            for (int edge = -1; edge <= 1; edge += 2)
            {
                mesh.SculptedOval(footing + new Vector3(edge * 0.165f, 0.84f, -0.17f), new Vector3(0.151f, 0.16f, 0.36f), dark);
                mesh.SculptedOval(footing + new Vector3(edge * 0.185f, 0.72f, -0.40f), new Vector3(0.102f, 0.20f, 0.092f), dark);
                mesh.SculptedOval(footing + new Vector3(edge * 0.190f, 0.562f, -0.48f), new Vector3(0.117f, 0.061f, 0.16f), dark);
                mesh.SculptedOval(footing + new Vector3(edge * 0.26f, 1.14f, -0.018f), new Vector3(0.075f, 0.28f, 0.083f), Shade(dark, 1.08f));
                mesh.SculptedOval(footing + new Vector3(edge * 0.101f, 2.00f, 0.074f), new Vector3(0.051f, 0.236f, 0.050f), dark, pointed: true);
                mesh.Box(footing + new Vector3(edge * 0.119f, 1.85f, -0.068f), new Vector3(0.032f, 0.025f, 0.047f), trim, metal: true);
            }
        }

        private static void BuildSanctuaryDoorway(StoneGeometry mesh, Color32 sandstone, Color32 glaze, Color32 bronze)
        {
            const float z = 6.15f;
            var shadowStone = Shade(sandstone, 0.72f);
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Pylon(new Vector3(side * 2.96f, 0f, z), 4.8f,
                    new Vector2(1.46f, 1.35f), new Vector2(0.82f, 1.21f), sandstone);
                mesh.Box(new Vector3(side * 2.37f, 1.87f, z), new Vector3(0.27f, 3.74f, 0.88f), shadowStone);
                mesh.Box(new Vector3(side * 2.94f, 2.20f, z - 0.66f), new Vector3(0.42f, 3.01f, 0.09f), glaze);
                mesh.Box(new Vector3(side * 2.94f, 3.72f, z - 0.72f), new Vector3(0.55f, 0.08f, 0.12f), bronze, metal: true);
                mesh.Box(new Vector3(side * 2.94f, 0.66f, z - 0.71f), new Vector3(0.56f, 0.08f, 0.12f), bronze, metal: true);
            }
            mesh.Box(new Vector3(0f, 4.14f, z), new Vector3(6.72f, 0.56f, 1.23f), sandstone);
            mesh.Box(new Vector3(0f, 4.48f, z), new Vector3(6.58f, 0.32f, 1.27f), bronze, metal: true);
            mesh.Box(new Vector3(0f, 4.85f, z), new Vector3(6.88f, 0.44f, 1.35f), sandstone);
            mesh.Pediment(new Vector3(0f, 5.0f, z - 0.72f), 5.55f, 1.94f, glaze, bronze);
        }

        private static void BuildWallBrazier(StoneGeometry mesh, int side, float z, Color32 bronze, bool gallery)
        {
            float x = side * 3.04f;
            mesh.Box(new Vector3(side * 3.24f, 3.68f, z), new Vector3(0.10f, 0.55f, 0.21f), Shade(bronze, 0.61f), metal: true);
            mesh.Box(new Vector3(side * 3.13f, 3.83f, z), new Vector3(0.35f, 0.095f, 0.17f), bronze, metal: true);
            mesh.Brazier(new Vector3(x, 2.51f, z), Shade(bronze, 0.68f), bronze);
            if (gallery)
            {
                var hook = new Vector3(x, 3.78f, z);
                for (int strand = 0; strand < 3; strand++)
                {
                    float angle = strand * Mathf.PI * 2f / 3f;
                    Vector3 rim = new Vector3(x + 0.27f * Mathf.Cos(angle), 2.68f, z + 0.27f * Mathf.Sin(angle));
                    mesh.LinkStrand(hook, rim, bronze);
                }
            }
            else mesh.Box(new Vector3(side * 3.18f, 2.58f, z), new Vector3(0.34f, 0.12f, 0.19f), bronze, metal: true);
        }

        private static void BuildWallRelief(StoneGeometry mesh, int side, float z,
            Color32 sandstone, Color32 glaze, Color32 bronze)
        {
            const float y = 3.29f;
            mesh.Box(new Vector3(side * 3.71f, y, z), new Vector3(0.21f, 2.42f, 2.36f), Shade(sandstone, 0.75f));
            mesh.ReliefPanel(side, new Vector3(side * 3.596f, y, z), 2.20f, Shade(sandstone, 0.97f));
            for (int edge = -1; edge <= 1; edge += 2)
            {
                mesh.Box(new Vector3(side * 3.574f, y + edge * 1.10f, z), new Vector3(0.05f, 0.09f, 2.30f), glaze);
                mesh.Box(new Vector3(side * 3.574f, y, z + edge * 1.10f), new Vector3(0.05f, 2.15f, 0.06f), Shade(bronze, 0.89f));
            }
        }

        private static Mesh BuildResonanceCore()
        {
            var mesh = new StoneGeometry();
            Vector3 crown = Vector3.up * 0.49f;
            Vector3 point = Vector3.down * 0.37f;
            Vector3[] edges = { Vector3.left * 0.30f, Vector3.forward * 0.30f, Vector3.right * 0.30f, Vector3.back * 0.30f };
            Color32[] glass =
            {
                new Color32(117, 238, 208, 255), new Color32(44, 166, 158, 255),
                new Color32(146, 252, 224, 255), new Color32(67, 181, 168, 255)
            };
            for (int i = 0; i < edges.Length; i++)
            {
                Vector3 next = edges[(i + 1) % edges.Length];
                mesh.Triangle(edges[i], next, crown, glass[i], emissive: true);
                mesh.Triangle(next, edges[i], point, Shade(glass[i], 0.77f), emissive: true);
            }
            var bronze = new Color32(184, 136, 65, 255);
            mesh.Box(Vector3.up * 0.025f, new Vector3(0.57f, 0.055f, 0.072f), bronze);
            mesh.Box(Vector3.up * 0.025f, new Vector3(0.072f, 0.055f, 0.57f), bronze);
            return mesh.Finish();
        }

        private static Mesh BuildWarningInlay()
        {
            var mesh = new StoneGeometry();
            var copper = new Color32(36, 107, 97, 255);
            var origin = new Vector3(0f, 0.002f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                var front = origin + Vector3.forward * 0.38f;
                var corner = origin + Vector3.right * (side * 0.69f);
                var back = origin + Vector3.back * 0.38f;
                var inset = origin + Vector3.right * (side * 0.52f);
                if (side < 0)
                {
                    mesh.Triangle(back, corner, inset, copper);
                    mesh.Triangle(inset, corner, front, copper);
                }
                else
                {
                    mesh.Triangle(inset, corner, back, copper);
                    mesh.Triangle(front, corner, inset, copper);
                }
            }
            return mesh.Finish();
        }

        private static Mesh BuildSandTrap()
        {
            var mesh = new StoneGeometry();
            var rim = new Color32(143, 104, 61, 255);
            var sand = new Color32(110, 73, 41, 255);
            mesh.Box(new Vector3(0f, 0.025f, 0f), new Vector3(4.55f, 0.05f, 1.18f), new Color32(47, 33, 24, 255));
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Box(new Vector3(side * 2.22f, 0.08f, 0f), new Vector3(0.21f, 0.15f, 1.30f), rim);
                mesh.Box(new Vector3(0f, 0.055f, side * 0.59f), new Vector3(4.46f, 0.10f, 0.13f), rim);
            }
            for (int i = 0; i < 9; i++)
            {
                float x = (i - 4) * 0.47f;
                float height = i % 3 == 1 ? 0.14f : 0.085f;
                mesh.Box(new Vector3(x, height * 0.5f + 0.05f, i % 2 == 0 ? 0.24f : -0.24f),
                    new Vector3(0.43f, height, 0.44f), Shade(sand, 0.79f + (i % 4) * 0.08f));
            }
            return mesh.Finish();
        }

        private static Mesh BuildHangingPillar()
        {
            var mesh = new StoneGeometry();
            var sandstone = new Color32(127, 113, 86, 255);
            var bronze = new Color32(192, 132, 58, 255);
            mesh.Box(new Vector3(2.16f, 4.69f, 0f), new Vector3(1.66f, 0.8f, 1.17f), Shade(sandstone, 0.69f));
            mesh.Box(new Vector3(1.92f, 3.45f, 0f), new Vector3(1.2f, 2.48f, 0.81f), sandstone);
            mesh.Box(new Vector3(1.92f, 2.20f, 0f), new Vector3(1.65f, 0.61f, 0.98f), Shade(sandstone, 0.78f));
            mesh.Box(new Vector3(0.65f, 1.72f, 0f), new Vector3(3.54f, 0.60f, 0.88f), sandstone);
            mesh.Box(new Vector3(0.65f, 1.49f, -0.46f), new Vector3(3.55f, 0.12f, 0.09f), bronze);
            for (int i = 0; i < 5; i++)
                mesh.Box(new Vector3(-0.69f + i * 0.66f, 1.73f, -0.46f), new Vector3(0.41f, 0.19f, 0.075f), Shade(bronze, 0.66f));
            return mesh.Finish();
        }

        private static Mesh BuildSpikeHousing()
        {
            var mesh = new StoneGeometry();
            var bronze = new Color32(152, 109, 65, 255);
            mesh.Box(new Vector3(-0.64f, 0.04f, 0f), new Vector3(3.45f, 0.085f, 1.08f), new Color32(53, 43, 35, 255));
            for (int side = -1; side <= 1; side += 2)
                mesh.Box(new Vector3(-0.64f, 0.09f, side * 0.52f), new Vector3(3.48f, 0.12f, 0.13f), bronze);
            for (int i = 0; i < 6; i++)
                mesh.Box(new Vector3(-2.1f + i * 0.58f, 0.08f, 0f), new Vector3(0.08f, 0.10f, 1.04f), Shade(bronze, 0.76f));
            return mesh.Finish();
        }

        private static Mesh BuildFloorSpikes()
        {
            var mesh = new StoneGeometry();
            var copper = new Color32(194, 128, 76, 255);
            for (int row = -1; row <= 1; row += 2)
            for (int i = 0; i < 6; i++)
                mesh.Spike(new Vector3(-2f + i * 0.52f, 0.08f, row * 0.24f), 0.31f,
                    i % 2 == 0 ? 0.63f : 0.50f, copper);
            return mesh.Finish();
        }

        private static Mesh BuildGateHousing(float x = 0f)
        {
            var mesh = new StoneGeometry();
            var bronze = new Color32(152, 109, 65, 255);
            mesh.Box(new Vector3(x, 4.29f, 0f), new Vector3(4.5f, 0.27f, 1.28f), bronze);
            for (int side = -1; side <= 1; side += 2)
                mesh.Box(new Vector3(x + side * 2.18f, 3.54f, 0f), new Vector3(0.28f, 1.66f, 0.79f), Shade(bronze, 0.72f));
            return mesh.Finish();
        }

        private static Mesh BuildPressureGate(float x = 0f)
        {
            var mesh = new StoneGeometry();
            var stone = new Color32(132, 101, 83, 255);
            var bronze = new Color32(207, 140, 65, 255);
            mesh.Box(new Vector3(x, 2.33f, 0f), new Vector3(4.12f, 1.9f, 0.64f), stone);
            mesh.Box(new Vector3(x, 1.40f, -0.12f), new Vector3(4.32f, 0.23f, 0.78f), bronze);
            for (int i = 0; i < 7; i++)
                mesh.Box(new Vector3(x + (i - 3) * 0.56f, 2.08f, -0.34f), new Vector3(0.15f, 1.10f, 0.11f), Shade(bronze, 0.78f));
            return mesh.Finish();
        }

        private static Mesh BuildRaisedStone(float side)
        {
            var mesh = new StoneGeometry();
            var stone = new Color32(138, 105, 80, 255);
            var rim = new Color32(190, 129, 72, 255);
            float x = side * 0.68f;
            mesh.Box(new Vector3(x, 0.18f, 0.07f), new Vector3(2.73f, 0.49f, 1.06f), stone);
            mesh.Box(new Vector3(x, 0.44f, 0.07f), new Vector3(2.81f, 0.13f, 1.10f), rim);
            for (int i = -1; i <= 1; i++)
                mesh.Box(new Vector3(x + i * 0.81f, 0.55f, 0.07f), new Vector3(0.70f, 0.12f, 0.82f), Shade(stone, 1.14f));
            return mesh.Finish();
        }

        private static Mesh BuildWeightPlate()
        {
            var mesh = new StoneGeometry();
            var stone = new Color32(131, 110, 79, 255);
            var bronze = new Color32(183, 124, 61, 255);
            mesh.Box(new Vector3(0f, 0.15f, 0f), new Vector3(3.35f, 0.28f, 1.32f), Shade(stone, 0.66f));
            mesh.Box(new Vector3(0f, 0.36f, 0f), new Vector3(2.74f, 0.27f, 0.96f), stone);
            mesh.PavingStone(new Vector3(0f, 0.55f, 0f), 2.86f, 1.06f, Shade(stone, 1.12f));
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Box(new Vector3(side * 1.34f, 0.565f, 0f), new Vector3(0.09f, 0.030f, 0.88f), bronze);
                mesh.Box(new Vector3(side * 0.92f, 0.47f, -0.49f), new Vector3(0.39f, 0.14f, 0.12f), bronze);
            }
            mesh.Box(new Vector3(0f, 0.571f, 0f), new Vector3(0.69f, 0.035f, 0.51f), bronze);
            return mesh.Finish();
        }

        private static Mesh BuildStoneGuardian(float x)
        {
            var mesh = new StoneGeometry();
            var stone = new Color32(127, 105, 84, 255);
            var bronze = new Color32(170, 120, 66, 255);
            var enamel = new Color32(55, 127, 112, 255);
            mesh.Box(new Vector3(x, 1.60f, 0f), new Vector3(4.0f, 0.47f, 0.78f), stone);
            mesh.Box(new Vector3(x, 1.41f, -0.37f), new Vector3(4.07f, 0.10f, 0.12f), bronze);
            mesh.Box(new Vector3(x, 2.39f, 0.05f), new Vector3(1.74f, 1.30f, 0.83f), Shade(stone, 0.91f));
            mesh.Box(new Vector3(x, 3.25f, -0.08f), new Vector3(0.99f, 0.98f, 0.94f), stone);
            mesh.Box(new Vector3(x, 3.78f, -0.07f), new Vector3(1.21f, 0.22f, 0.97f), bronze);
            mesh.Box(new Vector3(x, 3.20f, -0.57f), new Vector3(0.18f, 0.28f, 0.10f), Shade(stone, 1.12f));
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Box(new Vector3(x + side * 1.18f, 2.26f, 0.02f), new Vector3(0.53f, 1.27f, 0.85f), stone);
                mesh.Box(new Vector3(x + side * 1.18f, 1.97f, -0.38f), new Vector3(0.47f, 0.29f, 0.18f), bronze);
                mesh.Box(new Vector3(x + side * 0.49f, 3.32f, -0.13f), new Vector3(0.21f, 0.74f, 0.87f), Shade(bronze, 0.73f));
                mesh.Box(new Vector3(x + side * 0.28f, 3.36f, -0.55f), new Vector3(0.23f, 0.10f, 0.12f), enamel);
            }
            return mesh.Finish();
        }

        private static Mesh BuildFalsebeatSteps()
        {
            var mesh = new StoneGeometry();
            var stone = new Color32(139, 122, 88, 255);
            var bronze = new Color32(181, 133, 69, 255);
            for (int i = -1; i <= 1; i++)
            {
                float height = i == 0 ? 0.61f : 0.38f;
                float z = i * 0.27f;
                mesh.Box(new Vector3(i * 0.91f, height * 0.5f - 0.02f, z), new Vector3(0.82f, height, 0.98f), stone);
                mesh.PavingStone(new Vector3(i * 0.91f, height, z), 0.87f, 1.06f, Shade(stone, 1.09f));
                mesh.Box(new Vector3(i * 0.91f, height + 0.017f, z - 0.34f), new Vector3(0.64f, 0.030f, 0.068f), bronze);
            }
            return mesh.Finish();
        }

        private static Mesh BuildTurnInlay(float side)
        {
            var mesh = new StoneGeometry();
            var bronze = new Color32(185, 122, 70, 255);
            for (int i = 0; i < 3; i++)
            {
                float shift = i * -0.60f;
                var near = new Vector3(side * (0.34f + shift), 0.045f, -0.96f);
                var far = new Vector3(side * (0.34f + shift), 0.045f, 0.96f);
                var tip = new Vector3(side * (1.42f + shift), 0.045f, 0f);
                if (side > 0f) mesh.Triangle(near, far, tip, bronze);
                else mesh.Triangle(far, near, tip, bronze);
            }
            return mesh.Finish();
        }

        private static Mesh BuildBladeHousing(float side)
        {
            var mesh = new StoneGeometry();
            var stone = new Color32(130, 105, 78, 255);
            var bronze = new Color32(154, 110, 62, 255);
            var recess = new Color32(37, 30, 25, 255);
            mesh.Box(new Vector3(side * 3.30f, 1.29f, 0f), new Vector3(0.18f, 1.34f, 1.12f), recess);
            for (int edge = -1; edge <= 1; edge += 2)
            {
                mesh.Box(new Vector3(side * 3.14f, 1.29f, edge * 0.49f), new Vector3(0.37f, 1.34f, 0.15f), stone);
                mesh.Box(new Vector3(side * 2.94f, 1.29f, edge * 0.42f), new Vector3(0.09f, 1.17f, 0.10f), bronze, metal: true);
                mesh.Box(new Vector3(side * 3.14f, 1.29f + edge * 0.58f, 0f), new Vector3(0.37f, 0.18f, 1.12f), stone);
                mesh.Box(new Vector3(side * 3.09f, 1.29f + edge * 0.29f, 0f), new Vector3(0.14f, 0.08f, 0.79f), bronze, metal: true);
                for (int fastener = -1; fastener <= 1; fastener += 2)
                    mesh.Box(new Vector3(side * 2.88f, 1.29f + fastener * 0.38f, edge * 0.42f),
                        new Vector3(0.07f, 0.10f, 0.10f), Shade(bronze, 1.23f), metal: true);
            }
            mesh.Box(new Vector3(side * 3.59f, 1.29f, 0f), new Vector3(0.46f, 1.54f, 1.24f), stone);
            return mesh.Finish();
        }

        private static Mesh BuildWallBlade(float side)
        {
            var mesh = new StoneGeometry();
            var bronze = new Color32(147, 99, 55, 255);
            var blade = new Color32(127, 93, 70, 255);
            var edge = new Color32(229, 198, 152, 255);
            var engraved = new Color32(144, 113, 76, 255);
            mesh.Box(new Vector3(side * 3.47f, 1.29f, 0f), new Vector3(0.70f, 0.42f, 0.64f), Shade(bronze, 0.60f), metal: true);
            mesh.Box(new Vector3(side * 3.18f, 1.29f, 0f), new Vector3(0.32f, 0.52f, 0.70f), bronze, metal: true);
            for (int rail = -1; rail <= 1; rail += 2)
                mesh.Box(new Vector3(side * 2.93f, 1.29f + rail * 0.11f, 0f), new Vector3(0.46f, 0.075f, 0.63f),
                    Shade(bronze, 0.76f), metal: true);

            // Sections run from the curved tip to the collar. Thin bevels catch the light on either side.
            float[] stations = { 0.065f, 0.36f, 0.73f, 1.21f, 1.82f, 2.46f, 3.14f };
            float[] spine = { 1.55f, 1.46f, 1.42f, 1.44f, 1.48f, 1.51f, 1.51f };
            float[] cuttingEdge = { 1.55f, 1.27f, 1.10f, 0.99f, 1.02f, 1.11f, 1.21f };
            float[] halfThickness = { 0.012f, 0.09f, 0.16f, 0.21f, 0.22f, 0.22f, 0.22f };
            for (int i = 1; i < stations.Length; i++)
            {
                int previous = i - 1;
                float x0 = side * stations[previous], x1 = side * stations[i];
                float t0 = halfThickness[previous], t1 = halfThickness[i];
                mesh.BladeFace(new Vector3(x0, spine[previous], -t0), new Vector3(x0, spine[previous], t0),
                    new Vector3(x1, spine[i], t1), new Vector3(x1, spine[i], -t1), blade, side < 0f);
                for (int face = -1; face <= 1; face += 2)
                {
                    float bevel0 = Mathf.Lerp(cuttingEdge[previous], spine[previous], 0.27f);
                    float bevel1 = Mathf.Lerp(cuttingEdge[i], spine[i], 0.27f);
                    var shoulder0 = new Vector3(x0, bevel0, face * t0);
                    var shoulder1 = new Vector3(x1, bevel1, face * t1);
                    bool reverse = face * side > 0f;
                    mesh.BladeFace(shoulder0, new Vector3(x0, spine[previous], face * t0),
                        new Vector3(x1, spine[i], face * t1), shoulder1, blade, reverse);
                    mesh.BladeFace(new Vector3(x0, cuttingEdge[previous], 0f), shoulder0,
                        shoulder1, new Vector3(x1, cuttingEdge[i], 0f), edge, reverse, honed: true);
                    if (i >= 3)
                    {
                        float a = Mathf.Lerp(bevel0, spine[previous], 0.70f);
                        float b = Mathf.Lerp(bevel1, spine[i], 0.70f);
                        float reliefOffset = face * 0.004f;
                        mesh.BladeFace(new Vector3(x0, a - 0.018f, shoulder0.z + reliefOffset),
                            new Vector3(x0, a, shoulder0.z + reliefOffset), new Vector3(x1, b, shoulder1.z + reliefOffset),
                            new Vector3(x1, b - 0.018f, shoulder1.z + reliefOffset), engraved, reverse);
                    }
                    if (i == 5)
                    {
                        Vector3 upper0 = new Vector3(x0, bevel0 + (spine[previous] - bevel0) * 0.62f, face * (t0 + 0.005f));
                        Vector3 upper1 = new Vector3(x1, bevel1 + (spine[i] - bevel1) * 0.62f, face * (t1 + 0.005f));
                        Vector3 lower0 = new Vector3(x0, bevel0 + 0.012f, face * (t0 + 0.005f));
                        Vector3 lower1 = new Vector3(x1, bevel1 + 0.012f, face * (t1 + 0.005f));
                        for (int stroke = 0; stroke < 6; stroke++)
                        {
                            float from = 0.15f + stroke * 0.113f;
                            float to = 0.42f + (stroke - 2.5f) * 0.052f;
                            mesh.BladeFace(Vector3.Lerp(lower0, lower1, from), Vector3.Lerp(upper0, upper1, to),
                                Vector3.Lerp(upper0, upper1, to + 0.016f), Vector3.Lerp(lower0, lower1, from + 0.016f),
                                Shade(engraved, 1.18f), reverse);
                        }
                    }
                }
            }
            return mesh.Finish();
        }

        private static Texture2D BuildContactShadow()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 center = new Vector2((x + 0.5f) / size, (y + 0.5f) / size) * 2f - Vector2.one;
                float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.99f, center.sqrMagnitude));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(opacity * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Color32 Shade(Color32 color, float scale) => (Color32)((Color)color * scale);
        private static Color32 Mix(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);

        private sealed class StoneGeometry
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color32> colors = new List<Color32>();
            private readonly List<Vector2> textureCoordinates = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();
            private readonly List<int> torchTriangles = new List<int>();
            private readonly List<int> reliefFaces = new List<int>();

            internal void Box(Vector3 center, Vector3 size, Color32 tint, bool metal = false)
            {
                Vector3 s = size * 0.5f;
                Vector3 a = center + new Vector3(-s.x, -s.y, -s.z);
                Vector3 b = center + new Vector3(s.x, -s.y, -s.z);
                Vector3 c = center + new Vector3(s.x, s.y, -s.z);
                Vector3 d = center + new Vector3(-s.x, s.y, -s.z);
                Vector3 e = center + new Vector3(-s.x, -s.y, s.z);
                Vector3 f = center + new Vector3(s.x, -s.y, s.z);
                Vector3 g = center + new Vector3(s.x, s.y, s.z);
                Vector3 h = center + new Vector3(-s.x, s.y, s.z);
                Quad(a, d, c, b, Shade(tint, 0.83f), metal: metal);
                Quad(e, f, g, h, Shade(tint, 0.75f), metal: metal);
                Quad(a, e, h, d, Shade(tint, 0.91f), metal: metal);
                Quad(b, c, g, f, Shade(tint, 0.74f), metal: metal);
                Quad(d, h, g, c, tint, metal: metal);
                Quad(a, b, f, e, Shade(tint, 0.60f), metal: metal);
            }

            internal void ForkWall(float startWidth, float endWidth, float z, int side, Color32 tint)
            {
                Vector3 start = new Vector3(side * startWidth, 0f, z);
                Vector3 end = new Vector3(side * endWidth, 0f, z + 1f);
                Vector3 height = Vector3.up * 5.32f;
                Quad(start, end, end + height, start + height, tint, reverse: side < 0);
            }

            internal void Pediment(Vector3 center, float width, float height, Color32 panel, Color32 trim)
            {
                Vector3 left = center + Vector3.left * (width * 0.5f);
                Vector3 right = center + Vector3.right * (width * 0.5f);
                Vector3 peak = center + Vector3.up * height;
                Triangle(left, peak, right, panel);
                Triangle(left, right, peak, Shade(panel, 0.68f));
                LinkStrand(left, peak, trim, 0.055f);
                LinkStrand(peak, right, trim, 0.055f);
                LinkStrand(right, left, trim, 0.055f);

                Vector3 seal = center + new Vector3(0f, height * 0.46f, -0.035f);
                const int segments = 20;
                for (int i = 0; i < segments; i++)
                {
                    float start = i * (2f * Mathf.PI / segments);
                    float end = (i + 1) * (2f * Mathf.PI / segments);
                    Vector3 a = new Vector3(Mathf.Cos(start), Mathf.Sin(start), 0f);
                    Vector3 b = new Vector3(Mathf.Cos(end), Mathf.Sin(end), 0f);
                    Quad(seal + a * 0.23f, seal + b * 0.23f, seal + b * 0.29f, seal + a * 0.29f,
                        Shade(trim, 1.17f), metal: true);
                    Vector3 ray = (a + b).normalized;
                    LinkStrand(seal + ray * 0.34f, seal + ray * (i % 2 == 0 ? 0.48f : 0.41f), trim, 0.012f);
                }
            }

            internal void Brazier(Vector3 foot, Color32 bowl, Color32 trim)
            {
                const int segments = 16;
                for (int i = 0; i < segments; i++)
                {
                    float start = i * (2f * Mathf.PI / segments);
                    float end = (i + 1) * (2f * Mathf.PI / segments);
                    Vector3 a = new Vector3(Mathf.Cos(start), 0f, Mathf.Sin(start));
                    Vector3 b = new Vector3(Mathf.Cos(end), 0f, Mathf.Sin(end));
                    Vector3 rim = foot + Vector3.up * 0.17f;
                    Vector3 rimBase = rim - Vector3.up * 0.045f;
                    Quad(foot + a * 0.105f, rimBase + a * 0.26f, rimBase + b * 0.26f, foot + b * 0.105f,
                        Shade(bowl, i % 2 == 0 ? 1.0f : 0.90f), metal: true);
                    Quad(rimBase + a * 0.26f, rim + a * 0.28f, rim + b * 0.28f, rimBase + b * 0.26f,
                        trim, metal: true);
                    Quad(rim + a * 0.28f, rim + a * 0.225f, rim + b * 0.225f, rim + b * 0.28f,
                        Shade(trim, 1.15f), metal: true);
                    Triangle(rim - Vector3.up * 0.07f, rim + b * 0.225f, rim + a * 0.225f, Shade(bowl, 0.40f));
                }
            }

            internal void LinkStrand(Vector3 start, Vector3 end, Color32 tint, float radius = 0.016f)
            {
                Vector3 axis = (end - start).normalized;
                Vector3 right = Vector3.Cross(axis, Vector3.forward).normalized * radius;
                Vector3 back = Vector3.Cross(axis, right);
                Quad(start + right, start + back, end + back, end + right, tint, metal: true);
                Quad(start + back, start - right, end - right, end + back, Shade(tint, 0.89f), metal: true);
                Quad(start - right, start - back, end - back, end - right, tint, metal: true);
                Quad(start - back, start + right, end + right, end - back, Shade(tint, 0.89f), metal: true);
            }

            internal void Spike(Vector3 center, float width, float height, Color32 tint)
            {
                float r = width * 0.5f;
                Vector3 a = center + new Vector3(-r, 0f, -r);
                Vector3 b = center + new Vector3(r, 0f, -r);
                Vector3 c = center + new Vector3(r, 0f, r);
                Vector3 d = center + new Vector3(-r, 0f, r);
                Vector3 tip = center + Vector3.up * height;
                Triangle(a, tip, b, tint);
                Triangle(b, tip, c, Shade(tint, 0.74f));
                Triangle(c, tip, d, Shade(tint, 0.81f));
                Triangle(d, tip, a, Shade(tint, 0.90f));
            }

            internal void Pylon(Vector3 foot, float height, Vector2 lower, Vector2 upper, Color32 tint)
            {
                Vector3 a = foot + new Vector3(-lower.x * 0.5f, 0f, -lower.y * 0.5f);
                Vector3 b = foot + new Vector3(lower.x * 0.5f, 0f, -lower.y * 0.5f);
                Vector3 e = foot + new Vector3(-lower.x * 0.5f, 0f, lower.y * 0.5f);
                Vector3 f = foot + new Vector3(lower.x * 0.5f, 0f, lower.y * 0.5f);
                Vector3 d = foot + new Vector3(-upper.x * 0.5f, height, -upper.y * 0.5f);
                Vector3 c = foot + new Vector3(upper.x * 0.5f, height, -upper.y * 0.5f);
                Vector3 h = foot + new Vector3(-upper.x * 0.5f, height, upper.y * 0.5f);
                Vector3 g = foot + new Vector3(upper.x * 0.5f, height, upper.y * 0.5f);
                Quad(a, d, c, b, tint);
                Quad(e, f, g, h, Shade(tint, 0.85f));
                Quad(a, e, h, d, Shade(tint, 0.96f));
                Quad(b, c, g, f, Shade(tint, 0.84f));
            }

            internal void SculptedOval(Vector3 center, Vector3 radii, Color32 tint, bool metal = false, bool pointed = false)
            {
                const int rings = 12;
                const int sides = 20;
                int first = vertices.Count;
                tint.a = metal ? (byte)128 : (byte)0;
                for (int ring = 0; ring <= rings; ring++)
                {
                    float t = (ring + 0.001f) / (rings + 0.002f);
                    float profile = Mathf.Sin(Mathf.PI * t) * (pointed ? Mathf.Lerp(1.2f, 0.24f, t) : 1f);
                    float y = -Mathf.Cos(Mathf.PI * t) * radii.y;
                    for (int side = 0; side < sides; side++)
                    {
                        float angle = side * (2f * Mathf.PI / sides);
                        Vector3 point = center + new Vector3(Mathf.Sin(angle) * profile * radii.x, y, Mathf.Cos(angle) * profile * radii.z);
                        vertices.Add(point);
                        textureCoordinates.Add(new Vector2(point.x, point.z));
                        colors.Add(tint);
                        if (ring == rings) continue;
                        int a = first + ring * sides + side;
                        int b = first + ring * sides + (side + 1) % sides;
                        triangles.Add(a); triangles.Add(b); triangles.Add(a + sides);
                        triangles.Add(b); triangles.Add(b + sides); triangles.Add(a + sides);
                    }
                }
            }

            internal void ReliefPanel(int side, Vector3 center, float size, Color32 tint)
            {
                float r = size * 0.5f;
                reliefFaces.Add(vertices.Count);
                Quad(center + new Vector3(0f, -r, -side * r), center + new Vector3(0f, r, -side * r),
                    center + new Vector3(0f, r, side * r), center + new Vector3(0f, -r, side * r), tint,
                    reverse: true);
            }

            internal void VaultRoof(int row, float wallTop, Color32 tint)
            {
                float ridge = wallTop + 1.46f;
                const float slit = 0.48f;
                Quad(new Vector3(-3.98f, wallTop, row), new Vector3(-3.98f, wallTop, row + 1f),
                    new Vector3(-slit, ridge, row + 1f), new Vector3(-slit, ridge, row), tint, reverse: true);
                Quad(new Vector3(slit, ridge, row), new Vector3(slit, ridge, row + 1f),
                    new Vector3(3.98f, wallTop, row + 1f), new Vector3(3.98f, wallTop, row), tint, reverse: true);
                var sky = new Color32(164, 196, 217, 255);
                Vector3 a = new Vector3(-slit, ridge, row), b = new Vector3(slit, ridge, row);
                Vector3 c = new Vector3(slit, ridge, row + 1f), d = new Vector3(-slit, ridge, row + 1f);
                Triangle(a, b, c, sky, emissive: true);
                Triangle(a, c, d, sky, emissive: true);
            }

            internal void VaultEnd(float z, float wallTop, Color32 tint)
            {
                Box(new Vector3(0f, 5.93f, z), new Vector3(7.8f, 1.55f, 0.13f), tint);
                var left = new Vector3(-3.98f, wallTop, z);
                var right = new Vector3(3.98f, wallTop, z);
                var ridge = new Vector3(0f, wallTop + 1.46f, z);
                Triangle(left, ridge, right, tint);
                Triangle(left, right, ridge, tint);
            }

            internal void PavingStone(Vector3 center, float width, float depth, Color32 tint, float wear = 0.015f)
            {
                float x = width * 0.5f, z = depth * 0.5f;
                float bevel = Mathf.Min(wear, x * 0.33f);
                Vector3 a = center + new Vector3(-x + bevel, 0f, -z + bevel);
                Vector3 b = center + new Vector3(x - bevel, 0f, -z + bevel);
                Vector3 c = center + new Vector3(x - bevel, 0f, z - bevel);
                Vector3 d = center + new Vector3(-x + bevel, 0f, z - bevel);
                Vector3 e = center + new Vector3(-x, -0.037f, -z);
                Vector3 f = center + new Vector3(x, -0.037f, -z);
                Vector3 g = center + new Vector3(x, -0.037f, z);
                Vector3 h = center + new Vector3(-x, -0.037f, z);
                Quad(a, d, c, b, tint);
                Quad(e, a, b, f, Shade(tint, 0.92f));
                Quad(f, b, c, g, Shade(tint, 0.87f));
                Quad(g, c, d, h, Shade(tint, 0.92f));
                Quad(h, d, a, e, Shade(tint, 0.87f));
            }

            internal void Torch(Vector3 center)
            {
                int start = vertices.Count;
                vertices.Add(center + new Vector3(-0.64f, -0.58f, 0f));
                vertices.Add(center + new Vector3(-0.64f, 0.58f, 0f));
                vertices.Add(center + new Vector3(0.64f, 0.58f, 0f));
                vertices.Add(center + new Vector3(0.64f, -0.58f, 0f));
                textureCoordinates.Add(Vector2.zero);
                textureCoordinates.Add(Vector2.up);
                textureCoordinates.Add(Vector2.one);
                textureCoordinates.Add(Vector2.right);
                for (int i = 0; i < 4; i++) colors.Add(new Color32(255, 255, 255, 255));
                AddQuad(torchTriangles, start);
            }

            internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Color32 tint, bool emissive = false)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                tint.a = emissive ? (byte)255 : (byte)0;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 point = vertices[start + i];
                    textureCoordinates.Add(new Vector2(point.x, point.z));
                    colors.Add(tint);
                    triangles.Add(start + i);
                }
            }

            internal void BladeFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 tint, bool reverse, bool honed = false)
            {
                Quad(a, b, c, d, tint, reverse: reverse, metal: true, honed: honed);
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 tint,
                bool reverse = false, bool metal = false, bool honed = false)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                tint.a = honed ? (byte)175 : metal ? (byte)128 : (byte)0;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 point = vertices[start + i];
                    textureCoordinates.Add(new Vector2(point.x, point.z));
                    colors.Add(tint);
                }
                if (reverse)
                {
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                    triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
                }
                else AddQuad(triangles, start);
            }

            private static void AddQuad(List<int> indices, int start)
            {
                indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
                indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
            }

            internal Mesh Finish()
            {
                var mesh = new Mesh { name = "Greed stone corridor", hideFlags = HideFlags.HideAndDontSave };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0, textureCoordinates);
                if (reliefFaces.Count > 0)
                {
                    var reliefUv = new List<Vector3>(new Vector3[vertices.Count]);
                    foreach (int first in reliefFaces)
                    {
                        reliefUv[first] = new Vector3(0f, 0f, 1f);
                        reliefUv[first + 1] = new Vector3(0f, 1f, 1f);
                        reliefUv[first + 2] = new Vector3(1f, 1f, 1f);
                        reliefUv[first + 3] = new Vector3(1f, 0f, 1f);
                    }
                    mesh.SetUVs(1, reliefUv);
                }
                mesh.subMeshCount = torchTriangles.Count > 0 ? 2 : 1;
                mesh.SetTriangles(triangles, 0);
                if (torchTriangles.Count > 0) mesh.SetTriangles(torchTriangles, 1);
                mesh.RecalculateNormals();
                return mesh;
            }
        }

        private sealed class RunRoute
        {
            private const float BendLength = 5.4f;
            private const float BendDegrees = 42f;
            private readonly List<Bend> bends = new List<Bend>();

            internal readonly struct Pose
            {
                internal readonly Vector3 Position;
                internal readonly Quaternion Rotation;
                internal Pose(Vector3 position, Quaternion rotation)
                {
                    Position = position;
                    Rotation = rotation;
                }
            }

            private readonly struct Bend
            {
                internal readonly float Start, Degrees;
                private readonly float length, lateralShift;
                internal readonly Pose Entry;
                internal float End => Start + length;

                internal Bend(float start, float degrees, Pose entry, float length = BendLength, float lateralShift = 0f)
                {
                    Start = start;
                    Degrees = degrees;
                    Entry = entry;
                    this.length = length;
                    this.lateralShift = lateralShift;
                }

                internal Pose Sample(float distance)
                {
                    if (distance <= Start) return Advance(Entry, distance - Start);
                    float progress = Mathf.Clamp01((distance - Start) / length);
                    if (Degrees == 0f)
                    {
                        float shift = Mathf.SmoothStep(0f, lateralShift, progress);
                        float yaw = Mathf.Atan(lateralShift * 6f * progress * (1f - progress) / length) * Mathf.Rad2Deg;
                        return new Pose(Entry.Position + Entry.Rotation * new Vector3(shift, 0f, distance - Start),
                            Entry.Rotation * Quaternion.Euler(0f, yaw, 0f));
                    }
                    float radians = Degrees * progress * Mathf.Deg2Rad;
                    float radius = length / (Degrees * Mathf.Deg2Rad);
                    Vector3 offset = new Vector3((1f - Mathf.Cos(radians)) * radius, 0f, Mathf.Sin(radians) * radius);
                    var pose = new Pose(Entry.Position + Entry.Rotation * offset,
                        Entry.Rotation * Quaternion.Euler(0f, Degrees * progress, 0f));
                    return Advance(pose, Mathf.Max(0f, distance - End));
                }
            }

            internal void AddBend(float contact, float direction)
            {
                float start = contact - BendLength * 0.5f;
                if (bends.Count > 0) start = Mathf.Max(start, bends[bends.Count - 1].End);
                bends.Add(new Bend(start, direction * BendDegrees, Sample(start)));
            }

            internal void AddFork(float start, float lateralShift)
            {
                if (lateralShift != 0f)
                    bends.Add(new Bend(start, 0f, Sample(start), ModuleLength, lateralShift));
            }

            internal bool MoveUpcomingBend(float distance, float contact, float direction)
            {
                int last = bends.Count - 1;
                if (last < 0 || bends[last].Degrees == 0f || distance > bends[last].Start) return false;
                bends.RemoveAt(last);
                AddBend(contact, direction);
                return true;
            }

            internal bool HasBend(float start, float end)
            {
                foreach (Bend bend in bends)
                    if (start < bend.End && end > bend.Start) return true;
                return false;
            }

            internal void ForgetBefore(float distance)
            {
                while (bends.Count > 1 && bends[1].Start <= distance) bends.RemoveAt(0);
            }

            internal void Clear() => bends.Clear();

            internal Pose Sample(float distance)
            {
                if (bends.Count == 0) return new Pose(Vector3.forward * distance, Quaternion.identity);
                for (int i = bends.Count - 1; i > 0; i--)
                    if (distance >= bends[i].Start) return bends[i].Sample(distance);
                return bends[0].Sample(distance);
            }

            private static Pose Advance(Pose pose, float distance)
                => new Pose(pose.Position + pose.Rotation * (Vector3.forward * distance), pose.Rotation);
        }
    }
}
