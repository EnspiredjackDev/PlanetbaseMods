using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // The tracksuit is a temporary native character model. Pose its limbs after
    // Unity samples the idle clip, never mutate a shared clip or the world root.
    internal sealed class WorkoutPose : MonoBehaviour
    {
        private Character athlete;
        private ConstructionComponent station;
        private Transform pelvis, motion;
        private Transform[] holds;
        private readonly Limb[] arms = new Limb[2], legs = new Limb[2];
        private float seconds;
        private bool ready;
        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        internal static void Sample(Character person, ConstructionComponent item, float time)
        {
            var model = person.getGameObject().transform.Find("Character Model");
            if (model == null) return;
            var pose = model.GetComponent<WorkoutPose>();
            if (pose == null)
            {
                pose = model.gameObject.AddComponent<WorkoutPose>();
                pose.Bind(person,item);
            }
            pose.seconds = time;
        }
        private void Bind(Character person, ConstructionComponent item)
        {
            athlete = person;
            station = item;
            var model = item.getSelectionModel().transform;
            pelvis = transform.Find("Root/Pelvis");
            if (pelvis == null) return;
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "L_" : "R_";
                arms[i] = new Limb(pelvis.Find("Hip/Chest/"+side+"Clavicle/"+side+"Arm"),side+"Forearm",side+"Hand");
                legs[i] = new Limb(pelvis.Find(side+"Thigh"),side+"Shin",side+"Foot");
                if (arms[i].End == null || legs[i].End == null) return;
            }
            var type = item.getComponentType();
            if (type is ClimbingWall)
            {
                holds = new Transform[8];
                for (int i = 0; i < 8; i++) holds[i] = model.Find("Rung"+i);
            }
            else if (type is WeightBench || type is ExerciseBike || type is PunchingBag)
                motion = model.Find(type is WeightBench ? "Weights" : type is ExerciseBike ? "Crank" : "Pad");
            ready = true;
        }
        private sealed class Limb
        {
            private readonly Transform start, joint;
            internal readonly Transform End;
            internal Limb(Transform root, string middle, string end)
            {
                start = root;
                if (start == null) return;
                joint = start.Find(middle);
                if (joint != null) End = joint.Find(end);
            }
            // Law of cosines with a pole vector to keep knees forward and elbows out.
            internal void Reach(Vector3 target, Vector3 pole, bool foot)
            {
                var offset = target - start.position;
                var axis = offset.normalized;
                float a = Vector3.Distance(start.position,joint.position), b = Vector3.Distance(joint.position,End.position);
                float d = Mathf.Clamp(offset.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
                float along = (a*a-b*b+d*d)/(2*d);
                var bend = Vector3.ProjectOnPlane(pole,axis).normalized;
                var elbow = axis*along + bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var old = End.rotation;
                start.rotation = Quaternion.FromToRotation(joint.position-start.position,elbow)*start.rotation;
                joint.rotation = Quaternion.FromToRotation(End.position-joint.position,start.position+axis*d-joint.position)*joint.rotation;
                if (foot) End.rotation = old;
            }
        }
        private void LateUpdate()
        {
            if (!ready || station.isDestroyed() || athlete.isDestroyed() || athlete.getInteractionComponent() != station) return;
            var type = station.getComponentType();
            float phase = seconds * Mathf.PI * 2;
            float lift = .5f - .5f * Mathf.Cos(phase*.48f);
            float bag = Mathf.Sin(phase*.95f);
            float climb = seconds*.65f;
            if (motion != null)
            {
                if (type is WeightBench) motion.localPosition = new Vector3(0,1.23f+.34f*lift,.29f);
                if (type is ExerciseBike) motion.localRotation = Quaternion.Euler(360*seconds*.82f,0,0);
                if (type is PunchingBag) motion.localRotation = Quaternion.Euler(4*bag*bag,0,0);
            }
            if (holds != null)
                for (int j = 0; j < holds.Length; j++) holds[j].localPosition = Y*(.35f+.28f*Mathf.Repeat(j-climb,8));

            Vector3 hips = new Vector3(0,.78f,0);
            if (type is ExerciseBike) hips = new Vector3(0,.935f,-.055f);
            if (type is WeightBench) hips = new Vector3(0,.615f,0);
            if (type is RecoveryPod) hips = new Vector3(0,.69f,-.06f);
            if (type is PunchingBag) hips.z = -.34f + .045f*bag*bag;
            if (type is ClimbingWall) hips = new Vector3(0,1.14f+.04f*Mathf.Sin(phase*.65f),-.047f);
            pelvis.position = transform.TransformPoint(hips);
            for (int i = 0; i < 2; i++)
            {
                int side = 2*i-1;
                var hand = new Vector3(side*.39f,1.045f,.25f);
                var foot = new Vector3(side*.22f,.103f,.325f);
                if (type is ExerciseBike)
                {
                    hand = new Vector3(side*.26f,1.23f,.41f);
                    foot = motion.localPosition+motion.localRotation*(Y*(side*.145f))+Y*.1f+X*(side*.18f)-Z*.06f;
                }
                else if (type is WeightBench) hand = motion.localPosition+X*(side*.27f)-Y*.04f;
                else if (type is PunchingBag)
                {
                    float jab = Mathf.Pow(Mathf.Max(0,side*bag),4);
                    hand = new Vector3(side*(.18f-.09f*jab),1.36f+.06f*jab,-.12f+.33f*jab);
                    foot = hips + new Vector3(side*.21f,-.69f,side*.16f);
                }
                else if (type is ClimbingWall)
                {
                    hand = Grip(climb,5+i,side);
                    foot = Grip(climb,1+i,side,true);
                }
                else if (type is YogaMat)
                {
                    float angle = .9f+.85f*Mathf.Sin(phase*.16f);
                    hand = new Vector3(side*(.21f+.5f*Mathf.Cos(angle)),1.38f+.5f*Mathf.Sin(angle),.05f);
                    foot = new Vector3(side*.29f,.13f,0);
                }
                arms[i].Reach(transform.TransformPoint(hand),transform.TransformDirection(X*side-Y-Z),false);
                legs[i].Reach(transform.TransformPoint(foot),transform.TransformDirection(Z+X*(side*.19f)),true);
            }
        }
        private static Vector3 Grip(float climb, int row, int side, bool foot = false)
        {
            float step = climb + (row%2);
            int n = row+2*Mathf.FloorToInt(step/2);
            float u = Mathf.Clamp01((Mathf.Repeat(step,2)-1.45f)/.55f);
            float from = ((n%8)+side+1)%3 == 0 ? .39f : .23f;
            float to = (((n+2)%8)+side+1)%3 == 0 ? .39f : .23f;
            float reach = Mathf.Sin(u*Mathf.PI);
            // Withdraw the toe before passing the intervening hold, then set it down.
            if (foot) u = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.8f,u));
            var target = new Vector3(side*Mathf.Lerp(from,to,u),.35f+.28f*(n-climb+2*u),.26f-.12f*reach);
            return foot ? target-Z*.13f+Y*(.032f+.135f+.035f*reach) : target;
        }
        private void OnDestroy()
        {
            if (motion == null) return;
            motion.localRotation = Quaternion.identity;
            if (motion.name == "Weights") motion.localPosition = new Vector3(0,1.23f,.29f);
        }
    }
}
