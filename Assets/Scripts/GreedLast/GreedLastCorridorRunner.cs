using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GreedLast
{
    internal sealed class GreedLastCorridorRunner : IDisposable
    {
        private const float StrideMeters = 2.18f;
        private const float GroundShare = 0.36f;

        private readonly Transform root;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly Transform shadow;
        private readonly Mesh shadowMesh;
        private readonly Material shadowMaterial;
        private readonly Material castShadow;
        private static readonly int RunnerCourse = Shader.PropertyToID("_RunnerCourse");
        private static readonly int ShadowTint = Shader.PropertyToID("_Color");
        private static readonly int ShadowGroundY = Shader.PropertyToID("_GroundY");
        private static readonly int ShadowSlope = Shader.PropertyToID("_LightSlope");
        private static readonly int ShadowCenter = Shader.PropertyToID("_ShadowCenter");
        private static readonly int ShadowOpacity = Shader.PropertyToID("_Opacity");
        private readonly Transform hips, spine, head;
        private readonly Vector3 restHips;
        private readonly Leg leftLeg, rightLeg;
        private readonly Arm leftArm, rightArm;
        private readonly Transform braidTop, braidMiddle, braidEnd;
        private readonly Transform sashTop, sashEnd;

        internal bool HasGroundShadow => shadow != null;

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
            for (int i = 0; i < joints.Length; i++)
            {
                BindJoint joint = data.joints[i];
                Transform bone = new GameObject(joint.name) { hideFlags = HideFlags.HideAndDontSave, layer = avatar.layer }.transform;
                bone.SetParent(joint.parent < 0 ? root : joints[joint.parent], false);
                Vector3 position = new Vector3(joint.x, joint.y, joint.z);
                bone.localPosition = joint.parent < 0 ? position
                    : position - new Vector3(data.joints[joint.parent].x, data.joints[joint.parent].y, data.joints[joint.parent].z);
                joints[i] = bone;
                jointByName.Add(joint.name, bone);
                binds[i] = Matrix4x4.Translate(-position);
            }

            int count = data.positions.Length / 3;
            var vertices = new Vector3[count];
            var colors = new Color32[count];
            var weaveUv = new Vector2[count];
            var weights = new BoneWeight[count];
            bool hasMaterialTags = data.textiles != null && data.textiles.Length == count;
            for (int i = 0; i < count; i++)
            {
                int xyz = i * 3, jointsAt = i * 4;
                vertices[i] = new Vector3(data.positions[xyz], data.positions[xyz + 1], data.positions[xyz + 2]);
                colors[i] = new Color32(data.colors[xyz], data.colors[xyz + 1], data.colors[xyz + 2],
                    hasMaterialTags ? data.textiles[i] : (byte)0);
                weaveUv[i] = new Vector2(vertices[i].x + vertices[i].z * 0.43f, vertices[i].y);
                weights[i] = new BoneWeight
                {
                    boneIndex0 = data.influences[jointsAt], weight0 = data.strengths[jointsAt],
                    boneIndex1 = data.influences[jointsAt + 1], weight1 = data.strengths[jointsAt + 1],
                    boneIndex2 = data.influences[jointsAt + 2], weight2 = data.strengths[jointsAt + 2],
                    boneIndex3 = data.influences[jointsAt + 3], weight3 = data.strengths[jointsAt + 3]
                };
            }
            mesh = new Mesh { name = "Greed linen-clad runner", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.uv = weaveUv;
            mesh.SetTriangles(data.triangles, 0);
            mesh.bindposes = binds;
            mesh.boneWeights = weights;
            mesh.RecalculateNormals();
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

            hips = jointByName["root"];
            spine = jointByName["spine04"];
            head = jointByName["head"];
            restHips = hips.localPosition;
            leftLeg = new Leg(root, jointByName["upperleg01.L"], jointByName["lowerleg01.L"], jointByName["foot.L"]);
            rightLeg = new Leg(root, jointByName["upperleg01.R"], jointByName["lowerleg01.R"], jointByName["foot.R"]);
            leftArm = new Arm(root, jointByName, ".L", 1f);
            rightArm = new Arm(root, jointByName, ".R", -1f);
            jointByName.TryGetValue("greed_braid_top", out braidTop);
            jointByName.TryGetValue("greed_braid_middle", out braidMiddle);
            jointByName.TryGetValue("greed_braid_end", out braidEnd);
            jointByName.TryGetValue("greed_sash_top", out sashTop);
            jointByName.TryGetValue("greed_sash_end", out sashEnd);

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
            material.SetVector(RunnerCourse, new Vector4(sideStep, height, distance, 0f));

            float stride = running ? 1f - Mathf.Max(jump, slide) : 0f;
            float swing = Mathf.Cos((phase - 0.025f) * Mathf.PI * 2f) * stride;
            float weightShift = Mathf.Cos((phase - 0.17f) * Mathf.PI * 2f) * stride;
            float strideDip = (0.075f + Mathf.Cos((phase - 0.085f) * Mathf.PI * 4f) * 0.022f) * stride;
            hips.localPosition = restHips + new Vector3(weightShift * 0.021f,
                -strideDip - slide * 0.47f - stumble * 0.11f - Mathf.Abs(twist) * 0.10f - landing * 0.5f,
                0.025f * stride - slide * 0.18f);
            hips.localRotation = Quaternion.Euler(slide * -12f, swing * 6f + twist * 15f, -weightShift * 2.5f - twist * 8f);
            spine.localRotation = Quaternion.Euler((running ? 13f : 4f) + slide * 51f + stumble * 25f - jump * 16f,
                -swing * 10f + twist * 35f, weightShift * 2f - twist * 15f);
            head.localRotation = Quaternion.Euler((running ? -10f : -3f) - slide * 25f,
                swing * 2f - twist * 31f, twist * 13f);
            bool rightLeads = responseDirection > 0.01f;
            leftArm.Pose(-swing, stride, jump, slide, twist, stumble, leads: !rightLeads);
            rightArm.Pose(swing, stride, jump, slide, twist, stumble, leads: rightLeads);
            leftLeg.Pose(phase, running, jump, slide, twist, rear: rightLeads);
            rightLeg.Pose(Mathf.Repeat(phase + 0.5f, 1f), running, jump, slide, twist, rear: !rightLeads);
            if (braidTop != null && braidMiddle != null && braidEnd != null)
            {
                braidTop.localRotation = Quaternion.Euler(stride * 7f + jump * 11f - slide * 23f, 0f, -twist * 11f + swing * 5f);
                braidMiddle.localRotation = Quaternion.Euler(stride * 4f - slide * 11f, 0f,
                    stride * Mathf.Sin(phase * 2f * Mathf.PI - 0.5f) * 8f - twist * 8f);
                braidEnd.localRotation = Quaternion.Euler(jump * 7f, 0f, stride * Mathf.Sin(phase * 2f * Mathf.PI - 0.87f) * 9f);
            }
            if (sashTop != null && sashEnd != null)
            {
                // The loose fabric trails the hips and reaches its widest bend after the step.
                float follow = Mathf.Sin(phase * 2f * Mathf.PI - 0.8f) * stride;
                sashTop.localRotation = Quaternion.Euler(12f * stride + follow * 10f + jump * 13f + slide * 18f,
                    twist * 15f + follow * 5f, -follow * 9f - twist * 9f);
                sashEnd.localRotation = Quaternion.Euler(9f * stride + jump * 14f - follow * 11f,
                    -twist * 12f - follow * 7f, follow * 12f);
            }
            if (castShadow != null)
            {
                Vector3 lightSlope = heading * new Vector3(-0.40f, 0f, -0.49f);
                castShadow.SetVector(ShadowSlope, lightSlope);
                castShadow.SetVector(ShadowCenter, root.position + lightSlope * 0.75f);
                castShadow.SetFloat(ShadowOpacity, 0.33f - height * 0.13f);
            }

            if (shadow != null)
            {
                shadow.SetLocalPositionAndRotation(ground + heading * new Vector3(0.03f, 0.012f, -0.05f + slide * 0.13f), heading);
                shadow.localScale = new Vector3(0.79f + height * 0.54f, 1f, 1.22f + height * 0.59f + slide * 0.34f);
                float contact = castShadow == null ? 0.58f : 0.38f;
                shadowMaterial.SetColor(ShadowTint, new Color(0.066f, 0.048f, 0.038f, Mathf.Max(0f, contact - height * 0.42f)));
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
            private readonly Transform upper, elbow, wrist;
            private readonly Vector3 restUpper, restForearm;
            private readonly float side;

            internal Arm(Transform root, Dictionary<string, Transform> joints, string suffix, float side)
            {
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
                    baseJoint.localRotation = Quaternion.AngleAxis(26f, baseAxis.normalized);
                    middleJoint.localRotation = Quaternion.AngleAxis(34f, middleAxis.normalized);
                }
            }

            internal void Pose(float swing, float stride, float jump, float slide, float twist, float stumble, bool leads)
            {
                var upperDirection = new Vector3(side * (0.12f + 0.23f * Mathf.Abs(twist) + 0.40f * stumble),
                    -0.93f + 0.37f * jump + 0.32f * slide, swing * 0.64f + jump * (leads ? 0.84f : -0.34f) - slide * 0.39f);
                var forearmDirection = new Vector3(side * (0.03f + 0.16f * Mathf.Abs(twist)), -0.90f + 0.62f * stride
                    + 0.76f * jump + 0.25f * slide + 0.39f * stumble + swing * 0.27f,
                    0.19f + stride * 0.64f + 0.39f * slide + 0.15f * jump + swing * 0.26f);
                Quaternion shoulderFrame = upper.parent.rotation;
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
                float travel = StrideMeters * GroundShare;
                float contact = Mathf.InverseLerp(0f, GroundShare, phase);
                float swing = Mathf.InverseLerp(GroundShare, 1f, phase);
                // The swing matches the planted foot's speed at lift-off and contact.
                float swingSpeed = -StrideMeters * (1f - GroundShare);
                float edgeSpeed = swingSpeed * swing * (1f - swing) * (1f - 2f * swing);
                float reach = phase < GroundShare ? travel * 0.5f - phase * StrideMeters
                    : Mathf.SmoothStep(-travel * 0.5f, travel * 0.5f, swing) + edgeSpeed;
                float swingArc = Mathf.Sin(swing * Mathf.PI);
                float lift = swingArc * swingArc * Mathf.Lerp(0.30f, 0.22f, swing);
                float footPitch = phase < GroundShare
                    ? Mathf.SmoothStep(-11f, 0f, contact / 0.20f)
                        + Mathf.SmoothStep(0f, 21f, (contact - 0.56f) / 0.44f)
                    : Mathf.SmoothStep(21f, -11f, swing);
                if (!running) footPitch = 0f;
                var target = bindFoot + new Vector3(running ? -Mathf.Sign(bindFoot.x) * 0.037f : 0f,
                    running ? lift : 0f, running ? reach : 0f);
                // Roll around the sandal's contact point so the ankle follows the heel strike and toe-off.
                Vector3 sole = new Vector3(0f, -bindFoot.y, footPitch > 0f ? 0.145f : -0.064f);
                target += sole - Quaternion.Euler(footPitch, 0f, 0f) * sole;
                target = Vector3.Lerp(target, bindFoot + new Vector3(0f, rear ? 0.15f : 0.27f, rear ? -0.37f : 0.30f), jump);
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
                footPitch = Mathf.Lerp(footPitch, rear ? 24f : -15f, jump);
                footPitch = Mathf.Lerp(footPitch, rear ? 0f : -10f, slide);
                foot.rotation = root.rotation * Quaternion.Euler(footPitch, twist * 9f, 0f);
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
