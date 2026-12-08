using UnityEngine;
namespace FPS
{
    /// <summary>A hand-authored fast-rope pose for the project's shared Generic bone names.</summary>
    // SampleAnimation requires an Animator for these Generic clips in a player build; it is authored with the pose.
    [RequireComponent(typeof(Animator))]
    public sealed class HelicopterRappellerPose : MonoBehaviour
    {
        public Transform pelvis, leftShoulder, leftElbow, leftHand, rightShoulder, rightElbow, rightHand;
        public Transform leftHip, leftKnee, leftFoot, rightHip, rightKnee, rightFoot;
        public GameObject readyWeapon;
        public AnimationClip armedIdle, armedEquip;
        [Min(0)] public float footSoleHeight = .14f;
        public bool IsArmed => readyWeapon != null && readyWeapon.activeInHierarchy;
        public float EquipEnd => armedEquip != null ? armedEquip.length : 0f;
        [SerializeField] private Transform[] joints;
        [SerializeField] private Quaternion[] restRotations;
        [SerializeField] private Vector3 pelvisRest;
        [SerializeField] private Quaternion leftFootRest, rightFootRest;
        [SerializeField] private Transform[] poseTransforms;
        [SerializeField] private Vector3[] posePositions;
        [SerializeField] private Quaternion[] poseRotations;
        private Vector3[] landingPositions;
        private Quaternion[] landingRotations;
        public void CaptureRest()
        {
            poseTransforms=GetComponentsInChildren<Transform>(true);
            posePositions=new Vector3[poseTransforms.Length];
            poseRotations=new Quaternion[poseTransforms.Length];
            for(int i=0;i<poseTransforms.Length;i++)
            {
                posePositions[i]=poseTransforms[i].localPosition;
                poseRotations[i]=poseTransforms[i].localRotation;
            }
            joints = new[]{pelvis,leftShoulder,leftElbow,leftHand,rightShoulder,rightElbow,rightHand,leftHip,leftKnee,leftFoot,rightHip,rightKnee,rightFoot};
            restRotations=new Quaternion[joints.Length];
            for(int i=0;i<joints.Length;i++)if(joints[i]!=null)restRotations[i]=joints[i].localRotation;
            if(pelvis!=null)pelvisRest=pelvis.localPosition;
            if(leftFoot!=null)leftFootRest=Quaternion.Inverse(transform.rotation)*leftFoot.rotation;
            if(rightFoot!=null)rightFootRest=Quaternion.Inverse(transform.rotation)*rightFoot.rotation;
        }
        public void Pose(float hanging, float time, float touchdown = 4.25f) => SamplePose(hanging, time - touchdown);

        internal void SamplePose(float hanging, float groundedTime)
        {
            if(joints==null||joints.Length==0)CaptureRest();
            // Full reset makes seeking back from an armed pose deterministic.
            if(poseTransforms!=null)
                for(int i=0;i<poseTransforms.Length;i++)
                    if(poseTransforms[i]!=null && poseTransforms[i]!=transform)
                    {
                        poseTransforms[i].localPosition=posePositions[i];
                        poseTransforms[i].localRotation=poseRotations[i];
                    }
            bool grounded = groundedTime >= 0f;
            if (readyWeapon != null) readyWeapon.SetActive(groundedTime >= Mathf.Min(.15f, EquipEnd));
            for(int i=0;i<joints.Length;i++)if(joints[i]!=null)joints[i].localRotation=restRotations[i];
            if(pelvis==null)return;
            pelvis.localPosition=pelvisRest;
            pelvis.position-=Vector3.up*(.08f*(1-hanging));
            float height=Vector3.Distance(pelvis.position,transform.position);
            // Targets are relative to the pelvis in metres; solve each limb in world space
            // to avoid assuming the bone's local twist axis is the same across characters.
            // Hanging hands sit on the rope line in front of the face and chest, elbows out and down.
            Limb(leftShoulder,leftElbow,leftHand,Vector3.Lerp(new Vector3(-.4f,.05f,.02f),new Vector3(-.45f,.3f,.3f),hanging),
                Vector3.Lerp(new Vector3(-.3f,-.14f,.08f),new Vector3(-.02f,RopeUpperGrip,RopeClearance),hanging));
            Limb(rightShoulder,rightElbow,rightHand,Vector3.Lerp(new Vector3(.4f,.05f,.02f),new Vector3(.45f,.1f,.3f),hanging),
                Vector3.Lerp(new Vector3(.3f,-.14f,.08f),new Vector3(.02f,RopeLowerGrip,RopeClearance),hanging));
            Limb(leftHip,leftKnee,leftFoot,new Vector3(-.19f,-.38f,.16f*hanging),
                new Vector3(-.21f,-height+.12f+.08f*hanging,.07f));
            Limb(rightHip,rightKnee,rightFoot,new Vector3(.19f,-.38f,.12f*hanging),
                new Vector3(.21f,-height+.12f+.16f*hanging,-.06f));
            if(leftFoot!=null)leftFoot.rotation=transform.rotation*leftFootRest;
            if(rightFoot!=null)rightFoot.rotation=transform.rotation*rightFootRest;
            bool equipping = armedEquip != null && groundedTime < EquipEnd;
            var clip = equipping ? armedEquip : armedIdle;
            if (grounded && clip != null)
            {
                if(landingPositions==null)
                {
                    landingPositions=new Vector3[poseTransforms.Length];
                    landingRotations=new Quaternion[poseTransforms.Length];
                }
                for(int i=0;i<poseTransforms.Length;i++)
                {
                    landingPositions[i]=poseTransforms[i].localPosition;
                    landingRotations[i]=poseTransforms[i].localRotation;
                }
                float clipTime = equipping ? groundedTime : groundedTime - EquipEnd;
                clip.SampleAnimation(gameObject, equipping ? Mathf.Min(clipTime,clip.length) : Mathf.Repeat(clipTime,Mathf.Max(.01f,clip.length)));
                for(int i=0;i<poseTransforms.Length;i++)
                    if(poseTransforms[i]!=transform)
                    {
                        poseTransforms[i].localPosition=Vector3.Lerp(landingPositions[i],poseTransforms[i].localPosition,1-hanging);
                        poseTransforms[i].localRotation=Quaternion.Slerp(landingRotations[i],poseTransforms[i].localRotation,1-hanging);
                    }
            }
            if(leftFoot!=null && rightFoot!=null)
            {
                float plant=Mathf.SmoothStep(0,1,Mathf.Clamp01((groundedTime + .15f) / .15f));
                pelvis.position+=Vector3.up*(transform.position.y+footSoleHeight-Mathf.Min(leftFoot.position.y,rightFoot.position.y))*plant;
            }
        }
        /// <summary>Pelvis-relative heights of the upper and lower rope grip, and the rope's distance in front of the body.</summary>
        internal const float RopeUpperGrip = .72f, RopeLowerGrip = .42f, RopeClearance = .2f;

        /// <summary>Places the left hand on <paramref name="upper"/> and the right hand on <paramref name="lower"/>.</summary>
        internal void GripRope(Vector3 upper, Vector3 lower, float weight)
        {
            if (pelvis == null || weight <= 0f) return;
            SolveLimb(leftShoulder, leftElbow, leftHand, pelvis.position + transform.rotation * new Vector3(-.45f, .3f, .3f),
                Vector3.Lerp(leftHand != null ? leftHand.position : upper, upper, weight));
            SolveLimb(rightShoulder, rightElbow, rightHand, pelvis.position + transform.rotation * new Vector3(.45f, .1f, .3f),
                Vector3.Lerp(rightHand != null ? rightHand.position : lower, lower, weight));
        }

        internal void StepToArrival(Vector3 landing, Vector3 arrival, float progress)
        {
            var travel = Vector3.ProjectOnPlane(arrival - landing, Vector3.up);
            if (pelvis == null || leftFoot == null || rightFoot == null || travel.sqrMagnitude < .01f) return;
            bool leftFirst = Vector3.Dot(travel, transform.right) < 0f;
            float weight = Mathf.SmoothStep(0f, 1f, progress / .12f) * Mathf.SmoothStep(0f, 1f, (1f - progress) / .12f);
            PlantStep(leftHip, leftKnee, leftFoot, new Vector3(-.21f, 0f, .07f), landing, arrival, progress, leftFirst ? 0 : 1, weight);
            PlantStep(rightHip, rightKnee, rightFoot, new Vector3(.21f, 0f, -.06f), landing, arrival, progress, leftFirst ? 1 : 0, weight);
        }

        private void PlantStep(Transform hip, Transform knee, Transform foot, Vector3 stance, Vector3 landing,
            Vector3 arrival, float progress, int firstStep, float weight)
        {
            // Alternate four short steps. Each foot holds its ground point between swings.
            float frame = progress * 4f;
            int step = frame < firstStep + 2f ? firstStep : firstStep + 2;
            float swing = Mathf.Clamp01(frame - step);
            float previous = step < 2 ? 0f : (step - 1f) / 3f;
            float next = Mathf.Min(1f, (step + 1f) / 3f);
            float stride = Mathf.Lerp(previous, next, Mathf.SmoothStep(0f, 1f, swing));
            float lift = Mathf.Sin(swing * Mathf.PI) * .12f;
            Vector3 goal = Vector3.Lerp(landing, arrival, stride) + transform.rotation * stance + Vector3.up * (footSoleHeight + lift);
            Quaternion orientation = foot.rotation;
            Vector3 pole = pelvis.position + transform.rotation * new Vector3(stance.x, -.38f, .28f);
            SolveLimb(hip, knee, foot, pole, Vector3.Lerp(foot.position, goal, weight));
            foot.rotation = orientation;
        }

        private void Limb(Transform upper, Transform middle, Transform end, Vector3 bend, Vector3 target) =>
            SolveLimb(upper, middle, end, pelvis.position + transform.rotation * bend, pelvis.position + transform.rotation * target);

        private static void SolveLimb(Transform upper, Transform middle, Transform end, Vector3 pole, Vector3 goal)
        {
            if (upper == null || middle == null || end == null) return;
            float a=Vector3.Distance(upper.position,middle.position), b=Vector3.Distance(middle.position,end.position);
            Vector3 delta=goal-upper.position;
            float distance=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            Vector3 axis=delta.normalized;
            Vector3 side=Vector3.ProjectOnPlane(pole-upper.position,axis).normalized;
            float along=(a*a+distance*distance-b*b)/(2*distance);
            float height=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            Aim(upper,middle,upper.position+axis*along+side*height);
            Aim(middle,end,goal);
        }
        private static void Aim(Transform joint,Transform child,Vector3 target)
        {
            Vector3 from=child.position-joint.position,to=target-joint.position;
            if(from.sqrMagnitude>.000001f&&to.sqrMagnitude>.000001f)
                joint.rotation=Quaternion.FromToRotation(from,to)*joint.rotation;
        }
    }
}
