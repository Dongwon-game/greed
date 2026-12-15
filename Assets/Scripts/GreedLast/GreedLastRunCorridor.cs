using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GreedLast
{
    internal sealed class GreedLastRunCorridor : IDisposable
    {
        private const float ModuleLength = GreedLastRunCore.ForkPassageLengthMeters;
        private const float CameraHeight = 1.48f;
        private const float CameraFollowDistance = 2.78f;
        private const float ChaseFieldOfView = 56f;
        private const float ForkExitSpacing = GreedLastRunCore.ForkLaneSpacingMeters;
        private const float MaxForkTurnDegreesPerMeter = 30f;
        private const float ForkPortalInset = 0.48f;
        private const float LiveForkPortalHeight = 3.3f;
        private const int LiveForkModuleCount = (int)(GreedLastRunCore.ForkSteeringLengthMeters / ModuleLength);
        private const int BranchPreviewLength = 3;
        private const float ForkTravelSpeed = 11f;
        private const float GroundTrapRetreatDistance = 7.2f;
        private const int OfferingPortalBay = 5;
        private const int OfferingHallBay = 6;
        private const int CorePortalBay = 7;
        private const int CoreHallBay = 8;
        private const int OpenBay = 9;
        private const int ExitApproachBay = OpenBay + 3;
        private const int ExitPortalBay = ExitApproachBay + 1;
        private const int DeepHallBay = ExitPortalBay + 1;
        private const int BayKinds = DeepHallBay + 2;
        private const int CorridorLayer = 31;
        private static readonly int TrapWarningProperty = Shader.PropertyToID("_TrapWarning");
        private static readonly int TrapTelegraphProperty = Shader.PropertyToID("_TrapTelegraph");
        private static readonly Color32 SkyColor = new Color32(224, 62, 111, 255);
        private static readonly Color32 RoadIvory = new Color32(255, 223, 156, 255);
        private static readonly Color32 RoadShadow = new Color32(173, 114, 134, 255);
        private static readonly Color32 NightPlum = new Color32(43, 19, 48, 255);
        private static readonly Color32 Plum = new Color32(91, 41, 92, 255);
        private static readonly Color32 SunGold = new Color32(255, 199, 52, 255);
        private static readonly Color32 CoreGlow = new Color32(117, 238, 208, 255);
        private static readonly Color32 HazardRed = new Color32(255, 66, 38, 255);
        private static readonly Color32 HazardEdge = new Color32(255, 181, 108, 255);

        private readonly GameObject stage;
        private readonly Camera camera;
        private readonly Transform sky;
        private readonly Mesh skyMesh;
        private readonly GreedLastCorridorRunner runnerModel;
        private readonly Material stone;
        private readonly Mesh[] moduleMeshes;
        private readonly Mesh resonanceMesh;
        private readonly Mesh warningMarkMesh;
        private readonly Mesh forkMesh;
        private readonly Mesh[] liveForkMeshes;
        private readonly Transform[,] forkExitSleeves = new Transform[3, BranchPreviewLength];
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
        private bool movingForkInFlight;
        private bool liveForkGeometry;
        private float forkPreviewDistance;
        private float forkLateralPosition;
        private float forkRunnerYaw;
        private float forkChaseLateral;
        private Vector3 renderedRunnerPosition;
        private float runnerStrideOffset;

        internal Texture Texture => target;
        internal Sprite ContactShadow { get; }
        internal Vector3 RunnerGroundViewport { get; private set; }
        internal float RunnerHeading { get; private set; }
        internal float RunnerStrideDistance => renderedDistance + runnerStrideOffset;
        internal bool HasRunnerModel => runnerModel != null;
        internal bool HasRunnerGroundShadow => runnerModel?.HasGroundShadow == true;
        internal bool CorePickupVisible => resonanceCore.gameObject.activeSelf;
        internal bool RouteChoiceVisible { get; private set; }
        internal bool RouteTraversalActive { get; private set; }
        internal Vector3 ChasePosition => camera.transform.localPosition;
        internal float ChaseHeading => Mathf.DeltaAngle(0f, camera.transform.localEulerAngles.y);

        internal float MeasureForkLateralOffset()
        {
            if (forkModule == int.MinValue) return 0f;
            RunRoute.Pose entry = route.Sample(forkModule * ModuleLength);
            return Vector3.Dot(renderedRunnerPosition - entry.Position, entry.Rotation * Vector3.right);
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
            camera.fieldOfView = ChaseFieldOfView;
            camera.nearClipPlane = 0.22f;
            camera.farClipPlane = 72f;
            camera.cullingMask = 1 << CorridorLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyColor;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            contactShadowTexture = BuildContactShadow();
            runnerModel = GreedLastCorridorRunner.Create(stage.transform, contactShadowTexture);

            stone = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            skyMesh = BuildPosterSky();
            sky = CreateStoneMesh("Split sun and distant cliffs", skyMesh);
            sky.SetParent(camera.transform, false);
            sky.localPosition = Vector3.forward * 65f;
            resonanceMesh = BuildResonanceCore();
            resonanceCore = CreateStoneMesh("Resonance core pickup", resonanceMesh);
            resonanceCore.gameObject.SetActive(false);
            warningMarkMesh = BuildWarningInlay();
            moduleMeshes = new Mesh[BayKinds];
            moduleVertices = new Vector3[moduleMeshes.Length][];
            curvedVertices = new Vector3[moduleMeshes.Length][];
            for (int bay = 0; bay < moduleMeshes.Length; bay++)
            {
                moduleMeshes[bay] = BuildModule(bay);
                moduleVertices[bay] = moduleMeshes[bay].vertices;
                curvedVertices[bay] = new Vector3[moduleVertices[bay].Length];
            }
            for (int i = 0; i < modules.Length; i++)
                modules[i] = CreateStoneMesh("Causeway module", moduleMeshes[0]);
            forkMesh = BuildForkRoom(0, live: false);
            liveForkMeshes = new Mesh[LiveForkModuleCount];
            for (int i = 0; i < liveForkMeshes.Length; i++) liveForkMeshes[i] = BuildForkRoom(i, live: true);
            for (int i = 0; i < forkExitSleeves.GetLength(0); i++)
            {
                for (int section = 0; section < BranchPreviewLength; section++)
                {
                    Transform sleeve = CreateStoneMesh("Fork passage " + i + " module " + section, moduleMeshes[0]);
                    sleeve.gameObject.SetActive(false);
                    forkExitSleeves[i, section] = sleeve;
                }
            }
            traps = new[]
            {
                CreateTrap("center_sand_perfect", "Collapsing sand bed", BuildSandTrap(), Vector3.zero,
                    Vector3.zero, Vector3.zero, GroundTrapRetreatDistance),
                CreateTrap("right_pillar_clutch", "Right hanging pillar", BuildHangingPillar(), new Vector3(0.65f, 1.43f, 0f),
                    Vector3.up * 0.95f, Vector3.up * 3.8f, 2.6f, BuildGateHousing(0.65f)),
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
                runnerStrideOffset = 0f;
            }
            bool wasMovingFork = movingForkInFlight;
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
                && (resetRoute || resultSettled && renderedResultBlend < 1f
                    || distance != renderedDistance || renderedRunning != running || renderedResponse != responseProgress);
            float nextFieldOfView = Mathf.MoveTowards(camera.fieldOfView,
                RouteChoiceVisible && !liveForkGeometry ? 63f : ChaseFieldOfView,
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
            RunRoute.Pose runner = SampleRunnerPose(distance);
            float forwardStep = distance - renderedDistance;
            if (poseChanged && !resetRoute && renderedDistance >= 0f && forwardStep > 0f
                && (wasMovingFork || movingForkInFlight))
            {
                // Diagonal steering covers more ground than the course clock advances.
                Vector3 step = runner.Position - renderedRunnerPosition;
                step.y = 0f;
                runnerStrideOffset += Mathf.Max(0f, step.magnitude - forwardStep);
            }
            renderedRunnerPosition = runner.Position;
            bool retrieving = retrieval >= 0f && retrieval < 0.94f;
            if (resonanceCore.gameObject.activeSelf != retrieving) resonanceCore.gameObject.SetActive(retrieving);
            if (retrieving)
            {
                float draw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.94f, retrieval));
                // Sweep past the shoulder opposite the sash, then reach the visible
                // side of the runner's back. The countdown owns the entire motion.
                float remaining = 1f - draw;
                Vector3 offset = new Vector3(1.33f * remaining * (1f + draw),
                    Mathf.Lerp(1.04f, 1.18f, draw) + 0.18f * Mathf.Sin(draw * Mathf.PI),
                    Mathf.Lerp(-0.16f, 4.10f, remaining * remaining));
                resonanceCore.SetLocalPositionAndRotation(runner.Position + runner.Rotation * offset,
                    runner.Rotation * Quaternion.Euler(0f, 18f + retrieval * 158f, retrieval * 21f));
                resonanceCore.localScale = Vector3.one * Mathf.Lerp(1.28f, 0.06f, draw);
            }
            if (poseChanged)
            {
                runnerModel.Pose(runner.Position, runner.Rotation, distance + runnerStrideOffset,
                    running, response, responseProgress, responseDirection, missed);
                renderedRunning = running;
                renderedResponse = responseProgress;
            }
            RunnerHeading = Mathf.DeltaAngle(0f, runner.Rotation.eulerAngles.y);
            Vector3 ahead = route.Sample(distance + 2.1f).Position;
            Quaternion view = Quaternion.LookRotation(ahead - eye);
            ComposeForkChase(distance, followDistance, ref eye, ref view);
            camera.fieldOfView = nextFieldOfView;
            Vector3 composeOffset = view * Vector3.left * (compositionBlend * Mathf.Min(1.3f, camera.aspect * 0.82f));
            camera.transform.localPosition = eye + Vector3.up * Mathf.Lerp(CameraHeight, 1.69f, compositionBlend) + composeOffset;
            float lift = runnerModel != null ? runnerModel.LiftAboveGround : 0f;
            float airAim = Mathf.SmoothStep(0f, 3.5f, lift / 0.74f);
            camera.transform.localRotation = view * Quaternion.Euler(Mathf.Lerp(8.1f, 6.7f, compositionBlend) - airAim, 0f, -roll);
            sky.localPosition = new Vector3(-6f * Mathf.Sin(view.eulerAngles.y * Mathf.Deg2Rad), 0f, 65f);
            sky.localRotation = Quaternion.Euler(0f, 0f, roll);
            RunnerGroundViewport = camera.WorldToViewportPoint(stage.transform.TransformPoint(runner.Position));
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
            movingForkInFlight = liveForkGeometry = false;
            forkPreviewDistance = forkLateralPosition = forkRunnerYaw = forkChaseLateral = 0f;
            RouteChoiceVisible = RouteTraversalActive = false;
            HideForkPassages();
        }

        private bool UpdateFork(GreedLastRunSnapshot run, float courseDistance, bool lobby)
        {
            if (lobby) return false;
            if (run.ForkApproachActive || movingForkInFlight)
                return UpdateMovingFork(run, courseDistance);
            bool changed = false;
            bool choosing = run.ChoiceActive && run.ChoiceKind == GreedLastChoiceKind.Node;
            if (choosing && (forkModule == int.MinValue || forkChapter != run.ChapterIndex))
            {
                forkModule = Mathf.CeilToInt((courseDistance + forkDistanceOffset + 1f) / ModuleLength);
                forkChapter = run.ChapterIndex;
                forkExit = -1;
                liveForkGeometry = false;
                forkTravelDistance = courseDistance + forkDistanceOffset;
                changed = true;
            }
            if (RouteChoiceVisible && !choosing && run.ChoiceActive && run.ChoiceKind == GreedLastChoiceKind.Gift)
            {
                forkExit = run.ActiveRouteProfile == "안정 루트" ? 0 : run.ActiveRouteProfile == "압박 루트" ? 2 : 1;
                route.AddFork(forkModule * ModuleLength, ForkExitX(forkExit), ModuleLength);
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
            else if (forkModule != int.MinValue && courseDistance + forkDistanceOffset > ForkGateDistance + 8f
                && (forkExitSleeves[0, 0].gameObject.activeSelf || forkExitSleeves[1, 0].gameObject.activeSelf || forkExitSleeves[2, 0].gameObject.activeSelf))
            {
                HideForkPassages();
                changed = true;
            }
            return changed;
        }

        private bool UpdateMovingFork(GreedLastRunSnapshot run, float courseDistance)
        {
            bool changed = !movingForkInFlight;
            if (!movingForkInFlight)
            {
                movingForkInFlight = true;
                liveForkGeometry = true;
                forkModule = Mathf.RoundToInt((run.ForkEntranceDistance + forkDistanceOffset) / ModuleLength);
                forkChapter = run.ChapterIndex;
                forkExit = -1;
                forkPreviewDistance = forkTravelDistance = courseDistance + forkDistanceOffset;
                forkLateralPosition = forkRunnerYaw = forkChaseLateral = 0f;
            }

            if (run.Stopped)
            {
                movingForkInFlight = RouteChoiceVisible = RouteTraversalActive = false;
                HideForkPassages();
                return true;
            }

            float forkStart = forkModule * ModuleLength;
            bool preview = run.ForkSteeringOpen;
            if (!preview && forkExit < 0)
            {
                forkExit = Mathf.Clamp((int)run.ForkChannel - (int)GreedLastRunChannel.Left, 0, 2);
                route.AddFork(forkStart, ForkExitX(forkExit), GreedLastRunCore.ForkSteeringLengthMeters);
                changed = true;
            }

            // The route owns forward distance. Steering owns the runner's lateral position independently of the mesh.
            float distance = courseDistance + forkDistanceOffset;
            float step = distance - forkTravelDistance;
            float lateral = run.ForkApproachActive ? run.ForkLateralPosition : ForkExitX(forkExit);
            if (step > 0f)
            {
                float yaw = Mathf.Clamp(Mathf.Atan((lateral - forkLateralPosition) / step) * Mathf.Rad2Deg, -30f, 30f);
                // A late request can reverse the lateral velocity at the steering cutoff.
                // Let the body turn over the next strides without moving the lane or camera.
                float easedYaw = Mathf.LerpAngle(forkRunnerYaw, yaw, 1f - Mathf.Exp(-step * 4f));
                forkRunnerYaw = Mathf.MoveTowardsAngle(forkRunnerYaw, easedYaw, MaxForkTurnDegreesPerMeter * step);
                forkChaseLateral = Mathf.Lerp(forkChaseLateral, lateral, 1f - Mathf.Exp(-step * 0.85f));
            }
            forkLateralPosition = lateral;
            forkTravelDistance = distance;
            bool crossing = run.ForkApproachActive && !preview;
            changed |= RouteChoiceVisible != preview || RouteTraversalActive != crossing;
            RouteChoiceVisible = preview;
            RouteTraversalActive = crossing;
            movingForkInFlight = run.ForkApproachActive;
            if (changed) UpdateForkPassages();
            return changed;
        }

        private float ForkGateDistance => (forkModule + (liveForkGeometry ? LiveForkModuleCount : 1)) * ModuleLength;

        private void HideForkPassages()
        {
            foreach (Transform sleeve in forkExitSleeves)
                sleeve.gameObject.SetActive(false);
        }

        private void UpdateForkPassages()
        {
            float forkStart = forkModule * ModuleLength;
            RunRoute.Pose entry = route.Sample(forkStart);
            int connectedExit = forkExit >= 0 ? forkExit : 1;
            int firstPassageModule = forkModule + (liveForkGeometry ? LiveForkModuleCount : 1);
            int previewSections = liveForkGeometry ? BranchPreviewLength : 1;
            for (int i = 0; i < forkExitSleeves.GetLength(0); i++)
            {
                for (int section = 0; section < BranchPreviewLength; section++)
                {
                    Transform passage = forkExitSleeves[i, section];
                    bool visible = i != connectedExit && section < previewSections;
                    passage.gameObject.SetActive(visible);
                    if (!visible) continue;
                    passage.GetComponent<MeshFilter>().sharedMesh = moduleMeshes[SelectBay(firstPassageModule + section)];
                    passage.SetLocalPositionAndRotation(entry.Position + entry.Rotation
                        * new Vector3(ForkExitX(i), 0f, (firstPassageModule + section) * ModuleLength - forkStart), entry.Rotation);
                }
            }
        }

        internal bool TryGetForkExitViewport(int index, out Vector3 viewport)
        {
            viewport = Vector3.zero;
            if (!RouteChoiceVisible || index < 0 || index >= forkExitSleeves.GetLength(0)) return false;
            float forkStart = forkModule * ModuleLength;
            RunRoute.Pose entry = route.Sample(forkStart);
            float signHeight = liveForkGeometry ? LiveForkPortalHeight - 0.19f : 2.45f;
            float signDistance = ForkGateDistance - forkStart - (liveForkGeometry ? ForkPortalInset : 0f);
            Vector3 sign = entry.Position + entry.Rotation * new Vector3(ForkExitX(index), signHeight, signDistance);
            viewport = camera.WorldToViewportPoint(stage.transform.TransformPoint(sign));
            return viewport.z > 0f;
        }

        private static float ForkExitX(int index) => (index - 1) * ForkExitSpacing;

        private RunRoute.Pose SampleRunnerPose(float distance)
        {
            RunRoute.Pose track = route.Sample(distance);
            if (!movingForkInFlight) return track;

            float forkStart = forkModule * ModuleLength;
            RunRoute.Pose entry = route.Sample(forkStart);
            Vector3 center = distance < forkStart ? track.Position
                : entry.Position + entry.Rotation * (Vector3.forward * (distance - forkStart));
            Quaternion heading = distance < forkStart ? track.Rotation : entry.Rotation;
            return new RunRoute.Pose(center + entry.Rotation * (Vector3.right * forkLateralPosition),
                heading * Quaternion.Euler(0f, forkRunnerYaw, 0f));
        }

        private void ComposeForkChase(float distance, float followDistance, ref Vector3 eye, ref Quaternion view)
        {
            if (!liveForkGeometry) return;

            float end = ForkGateDistance;
            float blendIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(forkPreviewDistance, forkPreviewDistance + 4f, distance));
            float blendOut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end + followDistance, end + followDistance + 2f, distance));
            float blend = blendIn * (1f - blendOut);
            if (blend <= 0f) return;

            float start = forkModule * ModuleLength;
            RunRoute.Pose entry = route.Sample(start);
            float behind = distance - followDistance;
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end - 4f, end, distance));
            float side = Mathf.Lerp(forkChaseLateral, forkLateralPosition, settle);
            Vector3 center = behind < start ? route.Sample(behind).Position
                : entry.Position + entry.Rotation * (Vector3.forward * (behind - start));
            eye = Vector3.Lerp(eye, center + entry.Rotation * (Vector3.right * side), blend);
            view = Quaternion.Slerp(view, entry.Rotation, blend);
        }

        private void PlaceModule(int index, int moduleIndex)
        {
            float distance = moduleIndex * ModuleLength;
            int bay = SelectBay(moduleIndex);
            Mesh moduleMesh = moduleMeshes[bay];
            Transform module = modules[index];
            RunRoute.Pose origin = route.Sample(distance);
            module.SetLocalPositionAndRotation(origin.Position, origin.Rotation);
            MeshFilter filter = module.GetComponent<MeshFilter>();
            if (liveForkGeometry && moduleIndex >= forkModule && moduleIndex < forkModule + LiveForkModuleCount)
            {
                int forkSection = moduleIndex - forkModule;
                RunRoute.Pose entry = route.Sample(forkModule * ModuleLength);
                module.SetLocalPositionAndRotation(entry.Position + entry.Rotation * (Vector3.forward * (forkSection * ModuleLength)),
                    entry.Rotation);
                filter.sharedMesh = liveForkMeshes[forkSection];
                return;
            }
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
            const int routeBays = 44;
            int section = (moduleIndex % routeBays + routeBays) % routeBays;
            if (section >= 2 && section <= 5) return section - 1;
            if (section == 11 || section == 17) return OfferingPortalBay;
            if (section > 11 && section < 17) return OfferingHallBay;
            // The last fork ends at the core approach. The escape starts near the far edge of the core hall.
            if (section == 32) return CorePortalBay;
            if (section >= 33 && section <= 38) return CoreHallBay;
            if (section >= 39) return section == 40 ? ExitPortalBay : ExitApproachBay;
            if (section >= 23) return DeepHallBay + section % 2;
            return OpenBay + section % 3;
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
                        SetTrapLight(trap.Moving, warning, trap.Mark == null ? telegraph : 0f);
                        if (trap.Housing != null) SetTrapLight(trap.Housing, warning * 0.18f, telegraph * 0.38f);
                        if (trap.Mark != null)
                        {
                            trap.Mark.gameObject.SetActive(telegraph > 0f);
                            SetTrapLight(trap.Mark, 0f, telegraph);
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
                float retreatEnd = retreatOffset.y < 0f ? 0.82f : RetreatDistance;
                float retreat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, retreatEnd, passed));
                Vector3 offset = approachOffset * approach + retreatOffset * retreat;
                Root.SetLocalPositionAndRotation(Anchor.Position, Anchor.Rotation);
                Moving.localPosition = offset;
            }
        }

        private void SetTrapLight(Transform piece, float warning, float telegraph)
        {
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
            UnityEngine.Object.Destroy(skyMesh);
            foreach (Mesh mesh in moduleMeshes) UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(forkMesh);
            foreach (Mesh mesh in liveForkMeshes) UnityEngine.Object.Destroy(mesh);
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

        private static Mesh BuildPosterSky()
        {
            var mesh = new StoneGeometry();
            var sun = new Vector2(5.2f, 11.8f);
            const float radius = 15.6f;
            const int arcSegments = 24;
            for (int half = 0; half < 2; half++)
            {
                float startAngle = half == 0 ? Mathf.PI * 0.5f : -Mathf.PI * 0.5f;
                var center = new Vector3(sun.x + (half == 0 ? -0.65f : 1.24f), sun.y, 0.16f);
                for (int i = 0; i < arcSegments; i++)
                {
                    float first = startAngle + Mathf.PI * i / arcSegments;
                    float last = startAngle + Mathf.PI * (i + 1) / arcSegments;
                    Vector3 a = center + new Vector3(Mathf.Cos(first) * radius, Mathf.Sin(first) * radius, 0f);
                    Vector3 b = center + new Vector3(Mathf.Cos(last) * radius, Mathf.Sin(last) * radius, 0f);
                    a.x -= (a.y - center.y) * 0.115f;
                    b.x -= (b.y - center.y) * 0.115f;
                    mesh.Triangle(center, b, a, SunGold, emissive: true);
                }
            }

            // Screen-facing distant shapes use the same color palette and sit behind the collidable course.
            AddRidge(-62f, -32f, -26f, 13f, new Color32(106, 40, 93, 255));
            AddRidge(-46f, -19f, -12.5f, 6.5f, new Color32(135, 50, 105, 255));
            AddRidge(11f, 27f, 23f, 5.8f, new Color32(135, 50, 105, 255));
            AddRidge(21f, 44f, 36f, 16f, new Color32(106, 40, 93, 255));
            AddRidge(38f, 66f, 51f, 23f, NightPlum);
            mesh.Panel(-68f, 68f, -60f, -3.3f, -0.10f, new Color32(114, 42, 92, 255), emissive: true);
            return mesh.Finish();

            void AddRidge(float left, float right, float tip, float height, Color32 tint)
            {
                mesh.Triangle(new Vector3(left, -9f, 0f), new Vector3(tip, height, 0f),
                    new Vector3(right, -9f, 0f), tint, emissive: true);
            }
        }

        private static Mesh BuildForkRoom(int section, bool live)
        {
            var mesh = new StoneGeometry();
            float length = live ? GreedLastRunCore.ForkSteeringLengthMeters : ModuleLength;
            float sectionStart = section * ModuleLength;
            Color32[] signs =
            {
                new Color32(255, 223, 156, 255),
                new Color32(222, 161, 231, 255),
                new Color32(255, 185, 94, 255)
            };
            for (int row = 0; row < ModuleLength; row++)
            {
                float z = row + 0.5f;
                float nearFan = GreedLastRunCore.BuildForkLaneFan((sectionStart + row) / length);
                float farFan = GreedLastRunCore.BuildForkLaneFan((sectionStart + row + 1f) / length);
                float startWidth = 3.94f + ForkExitSpacing * nearFan;
                float endWidth = 3.94f + ForkExitSpacing * farFan;
                mesh.RoadStrip(-startWidth, startWidth, -endWidth, endWidth, 0f, row, row + 1f, RoadIvory);
                for (int side = -1; side <= 1; side += 2)
                    mesh.ForkEdge(startWidth, endWidth, row, side, NightPlum);
                float nearLaneSpacing = Mathf.Lerp(live ? GreedLastRunCore.ForkApproachLaneMeters : 0f, ForkExitSpacing, nearFan);
                float farLaneSpacing = Mathf.Lerp(live ? GreedLastRunCore.ForkApproachLaneMeters : 0f, ForkExitSpacing, farFan);
                for (int i = 0; i < signs.Length; i++)
                {
                    float nearX = (i - 1) * nearLaneSpacing;
                    float farX = (i - 1) * farLaneSpacing;
                    mesh.RoadStrip(nearX - 0.69f, nearX + 0.69f, farX - 0.69f, farX + 0.69f,
                        0.008f, row, row + 1f, RoadShadow);
                    mesh.Box(new Vector3((nearX + farX) * 0.5f, 0.025f, z), new Vector3(0.78f, 0.02f, 0.23f), signs[i]);
                }

                if (live && farLaneSpacing > 5.4f)
                {
                    // Two tapered seams divide the open causeway into separate routes by the gates.
                    float nearSeam = Mathf.Clamp01((nearLaneSpacing - 5.4f) / 2.6f) * 0.28f;
                    float farSeam = Mathf.Clamp01((farLaneSpacing - 5.4f) / 2.6f) * 0.28f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float near = side * nearLaneSpacing * 0.5f;
                        float far = side * farLaneSpacing * 0.5f;
                        mesh.RoadStrip(near - nearSeam, near + nearSeam, far - farSeam, far + farSeam,
                            0.014f, row, row + 1f, NightPlum);
                    }
                }
            }
            if (!live || section == LiveForkModuleCount - 1)
            {
                for (int i = 0; i < signs.Length; i++)
                {
                    float x = ForkExitX(i);
                    AddPortal(mesh, x, ModuleLength - ForkPortalInset, live ? 3.18f : 3.68f,
                        live ? LiveForkPortalHeight : 4.95f, Plum, signs[i]);
                    mesh.Box(new Vector3(x, 0.025f, ModuleLength - 0.20f), new Vector3(5.3f, 0.040f, 0.34f), signs[i]);
                }
            }
            Mesh room = mesh.Finish();
            room.name = live ? "Greed continuous fork module " + section : "Greed three-way causeway";
            return room;
        }

        private static Mesh BuildModule(int bay)
        {
            var mesh = new StoneGeometry();
            bool offering = bay == OfferingPortalBay || bay == OfferingHallBay;
            bool sanctuary = bay == CorePortalBay || bay == CoreHallBay;
            bool exit = bay == ExitApproachBay || bay == ExitPortalBay;
            Color32 cliff = offering ? new Color32(111, 47, 115, 255)
                : sanctuary ? new Color32(63, 35, 89, 255)
                : exit ? new Color32(89, 64, 104, 255)
                : bay >= DeepHallBay ? new Color32(104, 62, 119, 255) : Plum;
            Color32 floor = offering ? new Color32(246, 205, 160, 255)
                : sanctuary ? new Color32(246, 219, 186, 255)
                : exit ? new Color32(248, 226, 190, 255) : RoadIvory;

            for (int row = 0; row < ModuleLength; row++)
            {
                float z = row + 0.5f;
                float nearWidth = CausewayHalfWidth(bay, row);
                float farWidth = CausewayHalfWidth(bay, row + 1f);
                mesh.RoadStrip(-nearWidth, nearWidth, -farWidth, farWidth, 0f, row, row + 1f, floor);
                for (int side = -1; side <= 1; side += 2)
                {
                    mesh.ForkEdge(nearWidth, farWidth, row, side, NightPlum);
                    float nearEdge = side * (nearWidth - 0.18f);
                    float farEdge = side * (farWidth - 0.18f);
                    mesh.RoadStrip(nearEdge - 0.105f, nearEdge + 0.105f, farEdge - 0.105f, farEdge + 0.105f,
                        0.006f, row, row + 1f, RoadShadow);
                    if ((row + bay + (side == 1 ? 1 : 0)) % 3 == 0)
                        mesh.Box(new Vector3(side * 2.89f, 0.007f, z), new Vector3(0.13f, 0.024f, 0.46f), RoadShadow);
                }
            }

            // Long shadows and staggered rock silhouettes give speed cues even with solid-color surfaces.
            float sideOfRock = bay % 2 == 0 ? -1f : 1f;
            float rockZ = bay % 3 == 1 ? 5.35f : 1.62f;
            mesh.GroundShadow(sideOfRock, rockZ - 0.66f, rockZ + 0.94f, RoadShadow);
            if (bay == OfferingHallBay)
            {
                // Break the rising cliff line between the two offering gates. Both crowns
                // stay outside the road, with a staggered cadence as the runner passes.
                AddOfferingColumn(mesh, -5.37f, rockZ, 3.46f, cliff);
                AddOfferingColumn(mesh, 5.37f, 5.62f, 2.76f, cliff);
                return mesh.Finish();
            }
            float wingHeight = sanctuary ? 6.9f : offering ? 5.9f : 4.15f + (bay % 3) * 0.84f;
            mesh.Pylon(new Vector3(sideOfRock * 4.22f, -0.21f, rockZ), wingHeight,
                new Vector2(1.68f, 2.32f), new Vector2(0.36f, 0.72f), cliff, sideOfRock * 1.38f);
            mesh.Pylon(new Vector3(-sideOfRock * 5.13f, -1.06f, 6.23f), wingHeight * 0.72f,
                new Vector2(2.5f, 3.23f), new Vector2(0.3f, 1.0f), NightPlum, sideOfRock * 0.38f);

            switch (bay)
            {
                case 2:
                    AddGuardianProfile(mesh, 4.95f, 5.85f, cliff);
                    break;
                case 3:
                    AddGuardianProfile(mesh, -4.95f, 4.42f, cliff);
                    break;
                case 4:
                    mesh.Pylon(new Vector3(-4.3f, -0.15f, 6.0f), 7.05f,
                        new Vector2(1.54f, 1.25f), new Vector2(0.24f, 0.43f), NightPlum, -1.3f);
                    mesh.Pylon(new Vector3(4.65f, -0.15f, 6.8f), 5.15f,
                        new Vector2(1.63f, 1.43f), new Vector2(0.31f, 0.57f), Plum, 0.54f);
                    break;
                case OfferingPortalBay:
                    AddPortal(mesh, 0f, 4f, 3.68f, 5.82f, cliff, new Color32(221, 152, 226, 255));
                    break;
                case CorePortalBay:
                    AddCorePortal(mesh);
                    break;
                case DeepHallBay:
                case DeepHallBay + 1:
                    // Outward-leaning ribs leave a visible gap above the chamber.
                    for (int side = -1; side <= 1; side += 2)
                    {
                        bool high = side == (bay == DeepHallBay ? -1 : 1);
                        float x = side * 5.05f;
                        float z = high ? 3.45f : 5.62f;
                        float height = high ? 6.34f : 4.30f;
                        mesh.Box(new Vector3(x, 0.41f, z), new Vector3(1.56f, 0.86f, 1.84f), NightPlum);
                        mesh.Pylon(new Vector3(x, 0.84f, z), height,
                            new Vector2(1.33f, 1.23f), new Vector2(0.66f, 0.71f), cliff, side * 0.97f);
                        mesh.Box(new Vector3(x + side * 0.84f, height + 0.48f, z),
                            new Vector3(0.83f, 0.22f, 0.76f), new Color32(205, 133, 201, 255));
                    }
                    break;
                case CoreHallBay:
                    // Repeat the core-colored facets on the shoulders to lead toward the pickup.
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * 5.0f;
                        mesh.Pylon(new Vector3(x, -0.04f, 4.0f), 2.72f,
                            new Vector2(1.12f, 0.91f), new Vector2(0.58f, 0.66f), NightPlum, -side * 0.38f);
                        Vector3 lower = new Vector3(x - side * 0.24f, 1.70f, 3.62f);
                        Vector3 upper = new Vector3(x - side * 0.31f, 2.20f, 3.64f);
                        Vector3 halfInlay = Vector3.right * 0.17f;
                        mesh.Triangle(lower - halfInlay, upper - halfInlay, upper + halfInlay,
                            CoreGlow, emissive: true);
                        mesh.Triangle(lower - halfInlay, upper + halfInlay, lower + halfInlay,
                            CoreGlow, emissive: true);
                    }
                    break;
                case ExitApproachBay:
                case ExitPortalBay:
                    // Paired stepped pylons frame the exit without crossing the running lane.
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * 4.93f;
                        mesh.Box(new Vector3(x, 0.32f, 3.7f), new Vector3(1.86f, 0.64f, 2.3f), NightPlum);
                        mesh.Box(new Vector3(x, 0.82f, 3.7f), new Vector3(1.58f, 0.36f, 1.92f), cliff);
                        mesh.Pylon(new Vector3(x, 0.97f, 3.7f), 4.95f,
                            new Vector2(1.27f, 1.52f), new Vector2(0.61f, 0.76f), NightPlum, -side * 0.45f);
                        mesh.Box(new Vector3(x - side * 0.23f, 5.47f, 3.7f),
                            new Vector3(0.71f, 0.22f, 0.82f), SunGold);
                    }
                    if (bay == ExitPortalBay) AddPortal(mesh, 0f, 5.9f, 3.83f, 7.25f, cliff, SunGold);
                    break;
            }
            return mesh.Finish();
        }

        private static float CausewayHalfWidth(int bay, float z)
        {
            float silhouette = bay % 3 == 0 ? -0.27f : bay % 3 == 1 ? 0.17f : 0.38f;
            return 3.94f + silhouette * Mathf.Sin(Mathf.PI * z / ModuleLength);
        }

        private static void AddPortal(StoneGeometry mesh, float x, float z, float halfWidth, float height,
            Color32 stone, Color32 accent)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Pylon(new Vector3(x + side * halfWidth, -0.04f, z), height,
                    new Vector2(1.04f, 0.94f), new Vector2(0.74f, 0.81f), stone, -side * 0.42f);
                mesh.Box(new Vector3(x + side * (halfWidth - 0.30f), height - 0.73f, z - 0.45f),
                    new Vector3(0.43f, 0.25f, 0.14f), accent);
            }
            mesh.Box(new Vector3(x, height - 0.19f, z), new Vector3(halfWidth * 2f, 0.43f, 0.87f), stone);
            mesh.Triangle(new Vector3(x - 1.3f, height, z - 0.45f),
                new Vector3(x, height + 0.93f, z - 0.45f),
                new Vector3(x + 1.3f, height, z - 0.45f), accent, emissive: true);
        }

        private static void AddOfferingColumn(StoneGeometry mesh, float x, float z, float neck, Color32 stone)
        {
            mesh.Box(new Vector3(x, 0.29f, z), new Vector3(2.18f, 0.62f, 2.03f), stone);
            mesh.Pylon(new Vector3(x, 0.60f, z), neck - 0.60f,
                new Vector2(1.54f, 1.58f), new Vector2(0.94f, 1.02f), NightPlum, 0f);
            mesh.Box(new Vector3(x, neck, z), new Vector3(1.19f, 0.16f, 1.18f), SunGold);
            // Three faceted lotus petals, with a recessed outer pair and a lit central fold.
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Pylon(new Vector3(x + side * 0.22f, neck + 0.07f, z + 0.12f), 1.53f,
                    new Vector2(0.56f, 0.78f), new Vector2(0.14f, 0.31f), stone, side * 1.02f);
            }
            mesh.Pylon(new Vector3(x, neck + 0.07f, z - 0.18f), 0.98f,
                new Vector2(0.62f, 0.72f), new Vector2(1.01f, 0.94f), stone, 0f);
            mesh.Spike(new Vector3(x, neck + 1.05f, z - 0.18f), 1.01f, 0.97f,
                new Color32(221, 152, 226, 255));
        }

        private static void AddCorePortal(StoneGeometry mesh)
        {
            const float z = 3.85f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 5.0f;
                mesh.Pylon(new Vector3(x, -0.04f, z), 5.70f,
                    new Vector2(1.58f, 1.02f), new Vector2(0.92f, 0.84f), NightPlum, -side * 0.94f);
            }

            mesh.Box(new Vector3(0f, 5.68f, z), new Vector3(8.78f, 0.54f, 1.04f), NightPlum);
            mesh.Box(new Vector3(0f, 6.03f, z), new Vector3(6.18f, 0.28f, 1.04f), Plum);
            mesh.Box(new Vector3(0f, 6.34f, z), new Vector3(4.08f, 0.34f, 1.04f), NightPlum);
            mesh.Box(new Vector3(0f, 6.65f, z), new Vector3(2.21f, 0.30f, 1.04f), NightPlum);
            Vector3 left = new Vector3(-1.05f, 6.91f, z - 0.56f);
            Vector3 right = new Vector3(1.05f, 6.91f, z - 0.56f);
            Vector3 crown = new Vector3(0f, 7.82f, z - 0.56f);
            Vector3 point = new Vector3(0f, 6.29f, z - 0.56f);
            mesh.Triangle(left, crown, point, CoreGlow, emissive: true);
            mesh.Triangle(crown, right, point, Shade(CoreGlow, 0.70f), emissive: true);
        }

        private static void AddGuardianProfile(StoneGeometry mesh, float x, float z, Color32 stone)
        {
            // A simple jackal silhouette still reads when the surrounding course is moving.
            float side = Mathf.Sign(x);
            mesh.Pylon(new Vector3(x, -0.04f, z), 3.6f, new Vector2(1.62f, 1.53f),
                new Vector2(0.70f, 0.65f), stone, -side * 0.25f);
            mesh.Box(new Vector3(x - side * 0.23f, 3.5f, z), new Vector3(1.07f, 0.29f, 0.84f), SunGold);
            mesh.Pylon(new Vector3(x - side * 0.27f, 3.62f, z), 0.89f,
                new Vector2(1.16f, 0.91f), new Vector2(0.87f, 0.65f), NightPlum, -side * 0.12f);
            mesh.Box(new Vector3(x - side * 0.78f, 4.10f, z), new Vector3(1.37f, 0.39f, 0.78f), NightPlum);
            mesh.Pylon(new Vector3(x - side * 0.02f, 4.43f, z - 0.21f), 1.17f,
                new Vector2(0.41f, 0.36f), new Vector2(0.10f, 0.09f), NightPlum, side * 0.17f);
            mesh.Pylon(new Vector3(x - side * 0.40f, 4.43f, z + 0.19f), 1.02f,
                new Vector2(0.39f, 0.32f), new Vector2(0.09f, 0.09f), stone, side * 0.11f);
        }

        private static Mesh BuildResonanceCore()
        {
            var mesh = new StoneGeometry();
            Vector3 crown = Vector3.up * 0.49f;
            Vector3 point = Vector3.down * 0.37f;
            Vector3[] edges = { Vector3.left * 0.30f, Vector3.forward * 0.30f, Vector3.right * 0.30f, Vector3.back * 0.30f };
            Color32[] glass =
            {
                CoreGlow, new Color32(44, 166, 158, 255),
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
            Color32 copper = HazardRed;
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
            Color32 rim = HazardRed;
            Color32 sand = Plum;
            mesh.Box(new Vector3(0f, 0.025f, 0f), new Vector3(4.55f, 0.05f, 1.18f), NightPlum);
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
            Color32 sandstone = NightPlum;
            Color32 bronze = HazardRed;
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
            Color32 bronze = Plum;
            mesh.Box(new Vector3(-0.64f, 0.04f, 0f), new Vector3(3.45f, 0.085f, 1.08f), NightPlum);
            for (int side = -1; side <= 1; side += 2)
                mesh.Box(new Vector3(-0.64f, 0.09f, side * 0.52f), new Vector3(3.48f, 0.12f, 0.13f), bronze);
            for (int i = 0; i < 6; i++)
                mesh.Box(new Vector3(-2.1f + i * 0.58f, 0.08f, 0f), new Vector3(0.08f, 0.10f, 1.04f), Shade(bronze, 0.76f));
            return mesh.Finish();
        }

        private static Mesh BuildFloorSpikes()
        {
            var mesh = new StoneGeometry();
            Color32 copper = HazardRed;
            for (int row = -1; row <= 1; row += 2)
            for (int i = 0; i < 6; i++)
                mesh.Spike(new Vector3(-2f + i * 0.52f, 0.08f, row * 0.24f), 0.31f,
                    i % 2 == 0 ? 0.63f : 0.50f, copper);
            return mesh.Finish();
        }

        private static Mesh BuildGateHousing(float x = 0f)
        {
            var mesh = new StoneGeometry();
            mesh.Box(new Vector3(x, 4.66f, 0f), new Vector3(5.48f, 0.37f, 1.20f), Plum);
            for (int side = -1; side <= 1; side += 2)
                mesh.Pylon(new Vector3(x + side * 2.66f, -0.04f, 0f), 4.78f,
                    new Vector2(0.42f, 0.89f), new Vector2(0.29f, 0.70f), NightPlum, -side * 0.14f);
            return mesh.Finish();
        }

        private static Mesh BuildPressureGate(float x = 0f)
        {
            var mesh = new StoneGeometry();
            mesh.Box(new Vector3(x, 2.33f, 0f), new Vector3(4.12f, 1.9f, 0.64f), NightPlum);
            mesh.Box(new Vector3(x, 1.40f, -0.12f), new Vector3(4.32f, 0.25f, 0.78f), HazardRed, metal: true);
            mesh.Box(new Vector3(x, 1.32f, -0.49f), new Vector3(4.30f, 0.07f, 0.07f), HazardEdge, metal: true);
            mesh.Triangle(new Vector3(x - 0.48f, 2.26f, -0.33f), new Vector3(x + 0.48f, 2.26f, -0.33f),
                new Vector3(x, 1.73f, -0.33f), HazardRed, emissive: true);
            return mesh.Finish();
        }

        private static Mesh BuildRaisedStone(float side)
        {
            var mesh = new StoneGeometry();
            float x = side * 0.68f;
            mesh.Box(new Vector3(x, 0.18f, 0.07f), new Vector3(2.73f, 0.49f, 1.06f), NightPlum);
            mesh.Box(new Vector3(x, 0.44f, 0.07f), new Vector3(2.81f, 0.13f, 1.10f), Plum);
            mesh.Box(new Vector3(x, 0.45f, -0.49f), new Vector3(2.81f, 0.12f, 0.06f), HazardRed);
            for (int i = -1; i <= 1; i++)
                mesh.Spike(new Vector3(x + i * 0.81f, 0.45f, 0.07f), 0.61f,
                    i == 0 ? 0.34f : 0.24f, HazardRed);
            return mesh.Finish();
        }

        private static Mesh BuildWeightPlate()
        {
            var mesh = new StoneGeometry();
            Color32 stone = Plum;
            Color32 bronze = HazardRed;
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
            Color32 stone = NightPlum;
            Color32 bronze = HazardRed;
            Color32 enamel = HazardEdge;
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
            Color32 stone = Plum;
            Color32 bronze = HazardRed;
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
            Color32 bronze = SunGold;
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
            Color32 stone = Plum;
            Color32 bronze = HazardRed;
            Color32 recess = NightPlum;
            mesh.Pylon(new Vector3(side * 3.66f, -0.06f, 0f), 3.18f,
                new Vector2(0.91f, 1.40f), new Vector2(0.41f, 0.63f), recess, side * 0.34f);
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
            Color32 bronze = NightPlum;
            Color32 blade = HazardRed;
            Color32 edge = HazardEdge;
            Color32 engraved = new Color32(167, 43, 52, 255);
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
            private readonly List<int> triangles = new List<int>();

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

            internal void RoadStrip(float nearLeft, float nearRight, float farLeft, float farRight,
                float y, float near, float far, Color32 tint)
            {
                Quad(new Vector3(nearLeft, y, near), new Vector3(farLeft, y, far),
                    new Vector3(farRight, y, far), new Vector3(nearRight, y, near), tint);
            }

            internal void ForkEdge(float startWidth, float endWidth, float z, int side, Color32 tint)
            {
                Vector3 start = new Vector3(side * startWidth, -0.54f, z);
                Vector3 end = new Vector3(side * endWidth, -0.54f, z + 1f);
                Vector3 height = Vector3.up * 0.54f;
                Quad(start, end, end + height, start + height, tint, reverse: side > 0);
            }

            internal void GroundShadow(float side, float near, float far, Color32 tint)
            {
                var start = new Vector3(3.72f * side, 0.002f, near);
                var finish = new Vector3(3.72f * side, 0.002f, far);
                var tip = new Vector3(-0.42f * side, 0.002f, far + 0.65f);
                if (side < 0f) Triangle(start, finish, tip, tint);
                else Triangle(start, tip, finish, tint);
            }

            internal void Panel(float left, float right, float lower, float upper, float z, Color32 tint, bool emissive = false)
            {
                var a = new Vector3(left, lower, z);
                var b = new Vector3(left, upper, z);
                var c = new Vector3(right, upper, z);
                var d = new Vector3(right, lower, z);
                Triangle(a, b, c, tint, emissive);
                Triangle(a, c, d, tint, emissive);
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

            internal void Pylon(Vector3 foot, float height, Vector2 lower, Vector2 upper, Color32 tint, float lean)
            {
                Vector3 a = foot + new Vector3(-lower.x * 0.5f, 0f, -lower.y * 0.5f);
                Vector3 b = foot + new Vector3(lower.x * 0.5f, 0f, -lower.y * 0.5f);
                Vector3 e = foot + new Vector3(-lower.x * 0.5f, 0f, lower.y * 0.5f);
                Vector3 f = foot + new Vector3(lower.x * 0.5f, 0f, lower.y * 0.5f);
                Vector3 top = foot + new Vector3(lean, height, 0f);
                Vector3 d = top + new Vector3(-upper.x * 0.5f, 0f, -upper.y * 0.5f);
                Vector3 c = top + new Vector3(upper.x * 0.5f, 0f, -upper.y * 0.5f);
                Vector3 h = top + new Vector3(-upper.x * 0.5f, 0f, upper.y * 0.5f);
                Vector3 g = top + new Vector3(upper.x * 0.5f, 0f, upper.y * 0.5f);
                Quad(a, d, c, b, tint);
                Quad(e, f, g, h, Shade(tint, 0.85f));
                Quad(a, e, h, d, Shade(tint, 0.96f));
                Quad(b, c, g, f, Shade(tint, 0.84f));
                Quad(d, h, g, c, Shade(tint, 1.12f));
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

            internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Color32 tint, bool emissive = false)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                tint.a = emissive ? (byte)255 : (byte)0;
                for (int i = 0; i < 3; i++)
                {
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
                mesh.SetTriangles(triangles, 0);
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

            internal void AddFork(float start, float lateralShift, float length)
            {
                if (lateralShift != 0f)
                    bends.Add(new Bend(start, 0f, Sample(start), length, lateralShift));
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
