using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GreedLast
{
    internal sealed class GreedLastCorridorRunner : IDisposable
    {
        private const float StrideMeters = 2.28f;
        private const float GroundShare = 0.37f;
        private static readonly Color32 Aubergine = new Color32(44, 23, 46, 255);
        private static readonly Color32 Violet = new Color32(128, 43, 131, 255);
        private static readonly Color32 VioletShadow = new Color32(75, 25, 87, 255);
        private static readonly Color32 Ivory = new Color32(255, 232, 180, 255);
        private static readonly Color32 LinenShadow = new Color32(215, 166, 126, 255);
        private static readonly Color32 Terracotta = new Color32(193, 84, 44, 255);
        private static readonly Vector3 SashAnchor = new Vector3(-0.16f, 0.97f, -0.17f);
        private static readonly Vector3 SashFold = new Vector3(-0.42f, 0.84f, -0.47f);

        private readonly Transform root;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly Transform shadow;
        private readonly Mesh shadowMesh;
        private readonly Material shadowMaterial;
        private readonly Material castShadow;
        private static readonly int ShadowTint = Shader.PropertyToID("_Color");
        private static readonly int ShadowGroundY = Shader.PropertyToID("_GroundY");
        private static readonly int ShadowSlope = Shader.PropertyToID("_LightSlope");
        private static readonly int ShadowOpacity = Shader.PropertyToID("_Opacity");
        private readonly Transform hips, spine, head;
        private readonly Vector3 restHips;
        private readonly Leg leftLeg, rightLeg;
        private readonly Arm leftArm, rightArm;
        private readonly Transform sashTop, sashEnd;

        internal bool HasGroundShadow => shadow != null;
        internal float LiftAboveGround => Mathf.Max(0f, root.localPosition.y);

        internal static GreedLastCorridorRunner Create(Transform stage, Texture2D contactShadow)
        {
            TextAsset asset = Resources.Load<TextAsset>("GreedLast/PyramidRunner");
            Shader shader = Resources.Load<Shader>("GreedLast/RunnerSurface");
            if (asset == null || shader == null || !shader.isSupported) return null;
            return new GreedLastCorridorRunner(stage, JsonUtility.FromJson<RunnerAsset>(asset.text), shader, contactShadow);
        }

        private GreedLastCorridorRunner(Transform stage, RunnerAsset data, Shader shader, Texture2D contactShadow)
        {
            var avatar = new GameObject("Greed 3D runner") { hideFlags = HideFlags.HideAndDontSave, layer = stage.gameObject.layer };
            root = avatar.transform;
            root.SetParent(stage, false);
            var joints = new Transform[data.joints.Length];
            var jointByName = new Dictionary<string, Transform>(data.joints.Length, StringComparer.Ordinal);
            var binds = new Matrix4x4[joints.Length];
            var bindPositions = new Vector3[joints.Length];
            var replacedJoints = new bool[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                BindJoint joint = data.joints[i];
                Transform bone = new GameObject(joint.name) { hideFlags = HideFlags.HideAndDontSave, layer = avatar.layer }.transform;
                bone.SetParent(joint.parent < 0 ? root : joints[joint.parent], false);
                Vector3 position = joint.name switch
                {
                    "greed_sash_top" => SashAnchor,
                    "greed_sash_end" => SashFold,
                    _ => new Vector3(joint.x, joint.y, joint.z)
                };
                bindPositions[i] = position;
                bone.localPosition = joint.parent < 0 ? position : position - bindPositions[joint.parent];
                joints[i] = bone;
                jointByName.Add(joint.name, bone);
                binds[i] = Matrix4x4.Translate(-position);
                replacedJoints[i] = joint.name.StartsWith("greed_sash_", StringComparison.Ordinal)
                    || joint.name.StartsWith("greed_braid_", StringComparison.Ordinal);
            }

            hips = jointByName["root"];
            spine = jointByName["spine04"];
            head = jointByName["head"];
            jointByName.TryGetValue("greed_sash_top", out sashTop);
            jointByName.TryGetValue("greed_sash_end", out sashEnd);
            mesh = BuildPosterMesh(data, binds, replacedJoints, Array.IndexOf(joints, hips),
                Array.IndexOf(joints, jointByName["spine01"]), Array.IndexOf(joints, head),
                Array.IndexOf(joints, jointByName["upperleg01.L"]), Array.IndexOf(joints, jointByName["upperleg01.R"]),
                Array.IndexOf(joints, sashTop), Array.IndexOf(joints, sashEnd));
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var skin = avatar.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.sharedMaterial = material;
            skin.bones = joints;
            skin.rootBone = root;
            skin.localBounds = new Bounds(Vector3.up, new Vector3(2.5f, 3.5f, 2.8f));
            skin.quality = SkinQuality.Bone4;
            skin.shadowCastingMode = ShadowCastingMode.Off;

            Shader caster = Resources.Load<Shader>("GreedLast/RunnerCastShadow");
            if (caster != null && caster.isSupported)
            {
                castShadow = new Material(caster) { hideFlags = HideFlags.HideAndDontSave };
                castShadow.SetFloat(ShadowGroundY, stage.position.y);
                var projection = new GameObject("Greed runner projected shadow") { hideFlags = HideFlags.HideAndDontSave, layer = avatar.layer };
                projection.transform.SetParent(root, false);
                var projectedSkin = projection.AddComponent<SkinnedMeshRenderer>();
                projectedSkin.sharedMesh = mesh;
                projectedSkin.sharedMaterial = castShadow;
                projectedSkin.bones = joints;
                projectedSkin.rootBone = root;
                projectedSkin.localBounds = new Bounds(Vector3.up, new Vector3(5f, 4f, 5f));
                projectedSkin.quality = SkinQuality.Bone4;
                projectedSkin.shadowCastingMode = ShadowCastingMode.Off;
                projectedSkin.receiveShadows = false;
            }

            restHips = hips.localPosition;
            leftLeg = new Leg(root, jointByName["upperleg01.L"], jointByName["lowerleg01.L"], jointByName["foot.L"]);
            rightLeg = new Leg(root, jointByName["upperleg01.R"], jointByName["lowerleg01.R"], jointByName["foot.R"]);
            leftArm = new Arm(root, jointByName, ".L", 1f);
            rightArm = new Arm(root, jointByName, ".R", -1f);

            Shader shadowShader = Resources.Load<Shader>("GreedLast/RunnerGroundShadow");
            if (shadowShader != null && shadowShader.isSupported)
            {
                var ground = new GameObject("Greed runner ground shadow") { hideFlags = HideFlags.HideAndDontSave, layer = avatar.layer };
                shadow = ground.transform;
                shadow.SetParent(stage, false);
                shadowMesh = new Mesh { name = ground.name, hideFlags = HideFlags.HideAndDontSave };
                shadowMesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f),
                    new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
                shadowMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                shadowMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                shadowMaterial = new Material(shadowShader) { hideFlags = HideFlags.HideAndDontSave, mainTexture = contactShadow };
                ground.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
                var groundRenderer = ground.AddComponent<MeshRenderer>();
                groundRenderer.sharedMaterial = shadowMaterial;
                groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
                groundRenderer.receiveShadows = false;
            }
        }

        private static Mesh BuildPosterMesh(RunnerAsset data, Matrix4x4[] bindPoses, bool[] replacedJoints,
            int waist, int chest, int head, int leftThigh, int rightThigh, int sashTop, int sashEnd)
        {
            int count = data.positions.Length / 3;
            var vertices = new List<Vector3>(count + 48);
            var colors = new List<Color32>(count + 48);
            var outfit = new List<Vector3>(count + 48);
            var weights = new List<BoneWeight>(count + 48);
            var triangles = new List<int>(data.triangles.Length);
            var hidden = new bool[count];
            bool hasMaterialTags = data.textiles != null && data.textiles.Length == count;
            for (int i = 0; i < count; i++)
            {
                int xyz = i * 3, jointsAt = i * 4;
                var point = new Vector3(data.positions[xyz], data.positions[xyz + 1], data.positions[xyz + 2]);
                vertices.Add(point);
                var bakedColor = new Color32(data.colors[xyz], data.colors[xyz + 1], data.colors[xyz + 2], 255);
                byte textile = hasMaterialTags ? data.textiles[i] : (byte)0;
                colors.Add(hasMaterialTags ? PosterColor(textile) : bakedColor);
                outfit.Add(new Vector3(point.x, point.y, hasMaterialTags && textile == 255 ? 1f : 0f));
                weights.Add(new BoneWeight
                {
                    boneIndex0 = data.influences[jointsAt], weight0 = data.strengths[jointsAt],
                    boneIndex1 = data.influences[jointsAt + 1], weight1 = data.strengths[jointsAt + 1],
                    boneIndex2 = data.influences[jointsAt + 2], weight2 = data.strengths[jointsAt + 2],
                    boneIndex3 = data.influences[jointsAt + 3], weight3 = data.strengths[jointsAt + 3]
                });
                // The old wrap, belt and shoulder drape are overlays. Keep the fitted surface beneath them.
                bool oldWrap = hasMaterialTags && textile == 255;
                bool oldDrape = oldWrap;
                for (int influence = jointsAt; influence < jointsAt + 4; influence++)
                {
                    if (data.strengths[influence] <= 0f) continue;
                    int joint = data.influences[influence];
                    hidden[i] |= replacedJoints[joint];
                    oldWrap &= joint == waist || joint == leftThigh || joint == rightThigh;
                    oldDrape &= joint == chest;
                }
                hidden[i] |= oldWrap || oldDrape;
            }
            for (int i = 0; i < data.triangles.Length; i += 3)
            {
                int a = data.triangles[i], b = data.triangles[i + 1], c = data.triangles[i + 2];
                if (hidden[a] || hidden[b] || hidden[c]) continue;
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            static BoneWeight Rigid(int joint) => new BoneWeight { boneIndex0 = joint, weight0 = 1f };

            void AddFace(Color32 color, Vector3 a, BoneWeight boneA, Vector3 b, BoneWeight boneB, Vector3 c, BoneWeight boneC)
            {
                triangles.Add(vertices.Count);
                triangles.Add(vertices.Count + 1);
                triangles.Add(vertices.Count + 2);
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                for (int i = 0; i < 3; i++)
                {
                    colors.Add(color);
                    outfit.Add(Vector3.zero);
                }
                weights.Add(boneA);
                weights.Add(boneB);
                weights.Add(boneC);
            }

            void AddPanel(Color32 color, Vector3 a, int jointA, Vector3 b, int jointB, Vector3 c, int jointC)
                => AddFace(color, a, Rigid(jointA), b, Rigid(jointB), c, Rigid(jointC));

            if (hasMaterialTags)
            {
                const int foldCount = 12;
                Vector3 WrapPoint(int fold, float height, float width, float depth)
                {
                    float angle = fold * Mathf.PI * 2f / foldCount;
                    return new Vector3(Mathf.Sin(angle) * width, height, 0.020f + Mathf.Cos(angle) * depth);
                }

                Vector3 HemPoint(int fold)
                {
                    // The wrap crosses the hips on a diagonal and cuts upward at the trailing leg.
                    float angle = fold * Mathf.PI * 2f / foldCount;
                    float hem = 0.736f + 0.043f * Mathf.Sin(angle - 0.36f) + 0.022f * Mathf.Cos(angle * 2f);
                    return WrapPoint(fold, hem, 0.245f, 0.209f);
                }

                BoneWeight HemWeight(Vector3 point)
                {
                    float follow = Mathf.InverseLerp(0.015f, 0.202f, Mathf.Abs(point.x)) * 0.68f;
                    return new BoneWeight { boneIndex0 = waist, weight0 = 1f - follow,
                        boneIndex1 = point.x > 0f ? leftThigh : rightThigh, weight1 = follow };
                }

                BoneWeight belt = Rigid(waist);
                for (int fold = 0; fold < foldCount; fold++)
                {
                    int next = (fold + 1) % foldCount;
                    Vector3 top = WrapPoint(fold, 1.011f, 0.213f, 0.167f);
                    Vector3 nextTop = WrapPoint(next, 1.011f, 0.213f, 0.167f);
                    Vector3 baseOfBelt = WrapPoint(fold, 0.949f, 0.222f, 0.181f);
                    Vector3 nextBase = WrapPoint(next, 0.949f, 0.222f, 0.181f);
                    Vector3 hem = HemPoint(fold), nextHem = HemPoint(next);
                    Vector3 edge = Vector3.Lerp(hem, baseOfBelt, 0.13f);
                    Vector3 nextEdge = Vector3.Lerp(nextHem, nextBase, 0.13f);
                    BoneWeight hemBone = HemWeight(hem), nextHemBone = HemWeight(nextHem);
                    Color32 linen = fold == 3 || fold == 7 || fold == 10 ? LinenShadow : Ivory;
                    AddFace(Aubergine, top, belt, baseOfBelt, belt, nextTop, belt);
                    AddFace(Aubergine, nextTop, belt, baseOfBelt, belt, nextBase, belt);
                    AddFace(linen, baseOfBelt, belt, edge, hemBone, nextBase, belt);
                    AddFace(linen, nextBase, belt, edge, hemBone, nextEdge, nextHemBone);
                    AddFace(Aubergine, edge, hemBone, hem, hemBone, nextEdge, nextHemBone);
                    AddFace(Aubergine, nextEdge, nextHemBone, hem, hemBone, nextHem, nextHemBone);
                }
            }

            void AddHairLock(Vector3 a, Vector3 b, Vector3 ridge, Vector3 tip)
            {
                AddPanel(Aubergine, a, head, ridge, head, tip, head);
                AddPanel(Aubergine, ridge, head, b, head, tip, head);
                AddPanel(Aubergine, a, head, tip, head, b, head);
            }

            // The swept locks sit on the scalp, making the head readable from a moving rear camera.
            AddHairLock(new Vector3(-0.041f, 1.648f, 0.030f), new Vector3(0.026f, 1.642f, -0.024f),
                new Vector3(-0.050f, 1.684f, -0.049f), new Vector3(-0.174f, 1.690f, -0.182f));
            AddHairLock(new Vector3(-0.060f, 1.611f, 0.010f), new Vector3(0.013f, 1.598f, -0.059f),
                new Vector3(-0.076f, 1.640f, -0.086f), new Vector3(-0.196f, 1.625f, -0.213f));
            AddHairLock(new Vector3(-0.069f, 1.562f, -0.013f), new Vector3(-0.004f, 1.547f, -0.068f),
                new Vector3(-0.075f, 1.593f, -0.087f), new Vector3(-0.168f, 1.554f, -0.197f));

            if (sashTop >= 0 && sashEnd >= 0)
            {
                // Keep the belt edge pinned while a ridge and two points trail the hips.
                var upper = SashAnchor + new Vector3(0.034f, 0.028f, 0.010f);
                var lower = SashAnchor + new Vector3(-0.040f, -0.040f, 0.015f);
                var foldUpper = SashFold + new Vector3(0.025f, 0.094f, 0.012f);
                var foldLower = SashFold + new Vector3(-0.031f, -0.068f, 0.018f);
                var upperPoint = new Vector3(-0.819f, 0.764f, -0.834f);
                var lowerPoint = new Vector3(-0.757f, 0.539f, -0.911f);
                var notch = new Vector3(-0.677f, 0.685f, -0.785f);
                AddPanel(Violet, upper, waist, foldUpper, sashTop, SashFold, sashTop);
                AddPanel(VioletShadow, upper, waist, SashFold, sashTop, lower, waist);
                AddPanel(VioletShadow, lower, waist, SashFold, sashTop, foldLower, sashTop);
                AddPanel(Violet, foldUpper, sashTop, upperPoint, sashEnd, SashFold, sashTop);
                AddPanel(Violet, SashFold, sashTop, upperPoint, sashEnd, notch, sashEnd);
                AddPanel(VioletShadow, SashFold, sashTop, notch, sashEnd, lowerPoint, sashEnd);
                AddPanel(VioletShadow, SashFold, sashTop, lowerPoint, sashEnd, foldLower, sashTop);
            }

            var mesh = new Mesh { name = "Greed poster runner", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, outfit);
            mesh.SetTriangles(triangles, 0);
            mesh.bindposes = bindPoses;
            mesh.boneWeights = weights.ToArray();
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Color32 PosterColor(byte textile)
        {
            switch (textile)
            {
                case 40:
                case 88: return Aubergine;
                case 156: return Ivory;
                default: return Terracotta;
            }
        }

        internal void Pose(Vector3 position, Quaternion heading, float distance, bool running,
            GreedLastAvoidanceType response, float responseProgress, float responseDirection, bool missed)
        {
            float phase = Mathf.Repeat(distance / StrideMeters, 1f);
            float progress = Mathf.Clamp01(responseProgress);
            // Get into the action quickly, then leave time for the weight to return to the stride.
            float reaction = Mathf.SmoothStep(0f, 1f, progress / 0.29f)
                * Mathf.SmoothStep(1f, 0f, (progress - 0.46f) / 0.54f);
            float jump = !missed && response == GreedLastAvoidanceType.Jump ? reaction : 0f;
            float slide = !missed && response == GreedLastAvoidanceType.Slide ? reaction : 0f;
            float twist = !missed && response == GreedLastAvoidanceType.Twist ? reaction * responseDirection : 0f;
            float stumble = missed ? reaction : 0f;
            float landing = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.63f, 1f, progress)) * jump * 0.19f;
            float height = jump * 0.74f - landing;
            float sideStep = twist * 0.27f + responseDirection * (jump * 0.18f + slide * 0.16f);
            Vector3 ground = position + heading * (Vector3.right * sideStep);
            root.SetLocalPositionAndRotation(ground + Vector3.up * height, heading);

            float stride = running ? (1f - Mathf.Max(jump, slide)) * (1f - stumble * 0.38f) : 0f;
            float swing = Mathf.Cos((phase + 0.045f) * Mathf.PI * 2f) * stride;
            float support = Mathf.Cos((phase - 0.15f) * Mathf.PI * 2f) * stride;
            float compression = (0.092f + Mathf.Cos((phase - 0.16f) * Mathf.PI * 4f) * 0.025f) * stride;
            hips.localPosition = restHips + new Vector3(support * 0.009f,
                -compression - slide * 0.45f - stumble * 0.11f - Mathf.Abs(twist) * 0.08f - landing * 0.5f,
                0.038f * stride - slide * 0.18f);
            hips.localRotation = Quaternion.Euler(9f * stride - slide * 12f, swing * 8f + twist * 15f, -support * 1.5f - twist * 8f);
            spine.localRotation = Quaternion.Euler(4f + 24f * stride + slide * 56f + stumble * 27f - jump * 8f,
                -swing * 17f + twist * 35f, support * 3f - twist * 18f);
            head.localRotation = Quaternion.Euler(-3f - 18f * stride - slide * 27f - stumble * 8f,
                swing * 5f - twist * 31f, twist * 13f);
            bool rightLeads = responseDirection > 0.01f;
            leftArm.Pose(-swing, stride, jump, slide, twist, stumble, leads: !rightLeads);
            rightArm.Pose(swing, stride, jump, slide, twist, stumble, leads: rightLeads);
            leftLeg.Pose(phase, running, jump, slide, twist, rear: rightLeads);
            rightLeg.Pose(Mathf.Repeat(phase + 0.5f, 1f), running, jump, slide, twist, rear: !rightLeads);
            if (sashTop != null && sashEnd != null)
            {
                // The loose fabric trails the hips and reaches its widest bend after the step.
                float follow = Mathf.Sin(phase * 2f * Mathf.PI - 0.8f) * stride;
                sashTop.localRotation = Quaternion.Euler(-6f * stride + follow * 8f + jump * 13f + slide * 12f,
                    twist * 15f + follow * 5f, -follow * 9f - twist * 9f);
                sashEnd.localRotation = Quaternion.Euler(4f * stride + jump * 14f - follow * 11f,
                    -twist * 12f - follow * 7f, follow * 12f);
            }
            if (castShadow != null)
            {
                Vector3 lightSlope = heading * new Vector3(0.84f, 0f, 0.36f);
                castShadow.SetVector(ShadowSlope, lightSlope);
                castShadow.SetFloat(ShadowOpacity, 0.82f - height * 0.18f);
            }

            if (shadow != null)
            {
                Vector3 left = leftLeg.Sole, right = rightLeg.Sole;
                Vector3 contact = Vector3.Lerp(left, right, 0.5f + (left.y - right.y) * 4f);
                float separation = height + Mathf.Max(0f, contact.y);
                contact.y = 0.012f;
                shadow.SetLocalPositionAndRotation(ground + heading * contact, heading);
                shadow.localScale = new Vector3(0.62f + separation * 0.50f, 1f, 0.77f + separation * 0.54f + slide * 0.27f);
                float opacity = castShadow == null ? 0.58f : 0.32f;
                shadowMaterial.SetColor(ShadowTint, new Color(0.24f, 0.10f, 0.22f, Mathf.Max(0f, opacity - separation * 0.42f)));
            }
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
            if (castShadow != null) UnityEngine.Object.Destroy(castShadow);
            if (shadow != null)
            {
                UnityEngine.Object.Destroy(shadowMesh);
                UnityEngine.Object.Destroy(shadowMaterial);
                UnityEngine.Object.Destroy(shadow.gameObject);
            }
            UnityEngine.Object.Destroy(root.gameObject);
        }

        private sealed class Arm
        {
            private readonly Transform root;
            private readonly Transform upper, elbow, wrist;
            private readonly Vector3 restUpper, restForearm;
            private readonly float side;

            internal Arm(Transform root, Dictionary<string, Transform> joints, string suffix, float side)
            {
                this.root = root;
                upper = joints["upperarm01" + suffix];
                elbow = joints["lowerarm01" + suffix];
                wrist = joints["wrist" + suffix];
                this.side = side;
                restUpper = root.InverseTransformDirection(elbow.position - upper.position);
                restForearm = root.InverseTransformDirection(wrist.position - elbow.position);

                Vector3 index = joints["finger2-1" + suffix].position;
                Vector3 pinky = joints["finger5-1" + suffix].position;
                Vector3 palm = root.InverseTransformDirection(
                    Vector3.Cross((index + pinky) * 0.5f - wrist.position, index - pinky) * side).normalized;
                for (int finger = 2; finger <= 5; finger++)
                {
                    Transform baseJoint = joints[$"finger{finger}-1{suffix}"];
                    Transform middleJoint = joints[$"finger{finger}-2{suffix}"];
                    Transform tipJoint = joints[$"finger{finger}-3{suffix}"];
                    Vector3 baseAxis = Vector3.Cross(root.InverseTransformDirection(middleJoint.position - baseJoint.position), palm);
                    Vector3 middleAxis = Vector3.Cross(root.InverseTransformDirection(tipJoint.position - middleJoint.position), palm);
                    baseJoint.localRotation = Quaternion.AngleAxis(36f, baseAxis.normalized);
                    middleJoint.localRotation = Quaternion.AngleAxis(46f, middleAxis.normalized);
                }
            }

            internal void Pose(float swing, float stride, float jump, float slide, float twist, float stumble, bool leads)
            {
                float reach = 7f * stride + swing * 47f + jump * (leads ? 52f : -34f) - slide * 29f + stumble * 19f;
                float elbowBend = 14f + stride * 66f + swing * 13f + jump * 54f + slide * 65f + stumble * 27f;
                float upperAngle = reach * Mathf.Deg2Rad;
                float elbowAngle = (reach + elbowBend) * Mathf.Deg2Rad;
                var upperDirection = new Vector3(side * (0.18f + 0.30f * Mathf.Abs(twist) + 0.40f * stumble),
                    -Mathf.Cos(upperAngle), Mathf.Sin(upperAngle));
                var forearmDirection = new Vector3(side * (0.04f + 0.24f * Mathf.Abs(twist)),
                    -Mathf.Cos(elbowAngle), Mathf.Sin(elbowAngle));
                Quaternion shoulderFrame = root.rotation * Quaternion.Euler(0f, twist * 22f, 0f);
                upper.rotation = shoulderFrame * Quaternion.FromToRotation(restUpper, upperDirection);
                elbow.rotation = shoulderFrame * Quaternion.FromToRotation(restForearm, forearmDirection);
                wrist.localRotation = Quaternion.Euler(-5f * stride, 0f, side * (8f * stride + 9f * jump));
            }
        }

        private sealed class Leg
        {
            private readonly Transform root, thigh, shin, foot;
            private readonly float thighLength, shinLength;
            private readonly Vector3 bindThigh, bindShin, bindFoot;
            internal Vector3 Sole { get; private set; }

            internal Leg(Transform root, Transform thigh, Transform shin, Transform foot)
            {
                this.root = root;
                this.thigh = thigh;
                this.shin = shin;
                this.foot = foot;
                bindThigh = root.InverseTransformVector(shin.position - thigh.position);
                bindShin = root.InverseTransformVector(foot.position - shin.position);
                bindFoot = root.InverseTransformPoint(foot.position);
                thighLength = bindThigh.magnitude;
                shinLength = bindShin.magnitude;
            }

            internal void Pose(float phase, bool running, float jump, float slide, float twist, bool rear)
            {
                const float contactReach = 0.357f;
                const float heelDown = 0.23f;
                const float toeRise = 0.47f;
                float pushOff = contactReach - StrideMeters * GroundShare;
                float contact = phase / GroundShare;
                float swing = Mathf.InverseLerp(GroundShare, 1f, phase);
                bool planted = phase < GroundShare;
                // With the root advancing by distance, the planted sole stays fixed on the track.
                float swingSpeed = -StrideMeters * (1f - GroundShare);
                float edgeSpeed = swingSpeed * swing * (1f - swing) * (1f - 2f * swing);
                float reach = planted ? contactReach - phase * StrideMeters
                    : Mathf.SmoothStep(pushOff, contactReach, swing) + edgeSpeed;
                float swingArc = Mathf.Sin(Mathf.Pow(swing, 0.73f) * Mathf.PI);
                float lift = 0.44f * Mathf.Pow(Mathf.Max(0f, swingArc), 1.8f);
                float footPitch = planted
                    ? Mathf.SmoothStep(-13f, 0f, contact / heelDown)
                        + Mathf.SmoothStep(0f, 43f, (contact - toeRise) / (1f - toeRise))
                    : Mathf.SmoothStep(43f, 57f, swing / 0.22f) - Mathf.SmoothStep(0f, 70f, (swing - 0.22f) / 0.66f);
                if (!running) footPitch = 0f;
                var target = bindFoot + new Vector3(running ? -Mathf.Sign(bindFoot.x) * (0.082f - lift * 0.044f) : 0f,
                    running ? lift : 0f, running ? reach : 0f);
                // Move the support point from heel to toe while the sandal is flat.
                float roll = 0.5f;
                if (running)
                {
                    roll = planted
                        ? Mathf.SmoothStep(0f, 1f, (contact - heelDown) / (toeRise - heelDown))
                        : Mathf.SmoothStep(0f, 1f, (footPitch + 6f) / 12f);
                }
                Vector3 sole = new Vector3(0f, -bindFoot.y, Mathf.Lerp(-0.060f, 0.176f, roll));
                target += sole - Quaternion.Euler(footPitch, 0f, 0f) * sole;
                target = Vector3.Lerp(target, bindFoot + new Vector3(0f, rear ? 0.23f : 0.37f, rear ? -0.39f : 0.34f), jump);
                target = Vector3.Lerp(target, bindFoot + new Vector3(0f, 0f, rear ? -0.24f : 0.57f), slide);
                target.x -= twist * (0.14f - swingArc * 0.08f);
                Vector3 hip = root.InverseTransformPoint(thigh.position);
                Vector3 axis = (target - hip).normalized;
                float span = Mathf.Clamp(Vector3.Distance(target, hip), Mathf.Abs(thighLength - shinLength) + 0.001f,
                    thighLength + shinLength - 0.001f);
                Vector3 kneeForward = Vector3.ProjectOnPlane(Vector3.forward, axis).normalized;
                float along = (thighLength * thighLength - shinLength * shinLength + span * span) / (2f * span);
                float bend = Mathf.Sqrt(Mathf.Max(0f, thighLength * thighLength - along * along));
                Vector3 knee = hip + axis * along + kneeForward * bend;
                thigh.rotation = root.rotation * Quaternion.FromToRotation(bindThigh, knee - hip);
                shin.rotation = root.rotation * Quaternion.FromToRotation(bindShin, hip + axis * span - knee);
                footPitch = Mathf.Lerp(footPitch, rear ? 46f : -17f, jump);
                footPitch = Mathf.Lerp(footPitch, rear ? 0f : -10f, slide);
                Quaternion sandal = Quaternion.Euler(footPitch, twist * 9f, 0f);
                foot.rotation = root.rotation * sandal;
                Sole = root.InverseTransformPoint(foot.position) + sandal * sole;
            }
        }

        [Serializable]
        private sealed class RunnerAsset
        {
            public BindJoint[] joints;
            public float[] positions, strengths;
            public int[] influences, triangles;
            public byte[] colors, textiles;
        }

        [Serializable]
        private sealed class BindJoint
        {
            public string name;
            public int parent;
            public float x, y, z;
        }
    }
}
