using UnityEngine;
using UnityEngine.SceneManagement;
using HumanosVsPalomas.MarketMotion;

namespace HumanosVsPalomas
{
    /// <summary>Follow the animated hands after the controller has evaluated the current pose.</summary>
    sealed class ErrandProps
    {
        /// <summary>
        /// Seconds from the start of a purchase until the folded paper is in the hand: 33 network ticks, the
        /// end of the lift in Collect at 52% of the 2.1 s clip. The host awards the errand at this moment.
        /// </summary>
        public const float PaperContact = 33f / 30;

        static readonly int Purchase = Animator.StringToHash("BuyPaper");
        static readonly int Read = Animator.StringToHash("ReadPaper");
        static readonly int Post = Animator.StringToHash("PostLetter");
        static readonly int Feed = Animator.StringToHash("Feed");
        readonly Transform root, left, right, leftArm, rightArm;
        readonly Animator animator;
        readonly Scene plaza;
        Transform folded, open, letter;
        Transform[] crumbs;
        readonly PaperGrip grip;
        int toss = -1;
        Vector3 launch;

        public ErrandProps(Animator animator) : this(animator, animator.gameObject.scene) { }

        /// <summary>
        /// Name the plaza for a body kept outside its scene. The host's players live under the network session,
        /// and other props than the neighbours' would give them away.
        /// </summary>
        public ErrandProps(Animator animator, Scene plaza)
        {
            this.animator = animator;
            this.plaza = plaza;
            root = animator.transform;
            left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            right = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            grip = new PaperGrip(animator);
        }

        Transform Create(string name)
        {
            var model = MarketHandProps.Resolve(plaza, name);
            return Object.Instantiate(model, root).transform;
        }

        static void Visible(Transform t, bool show)
        {
            if (t && t.gameObject.activeSelf != show)
                t.gameObject.SetActive(show);
        }

        public void Pose(bool carry)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            int hash = state.shortNameHash;
            float t = state.normalizedTime;
            carry |= grip.LiftingToRead;
            if (hash == Purchase || carry)
            {
                if (!folded)
                    folded = Create("FoldedPaper");
                if (hash == Purchase)
                    Collect(t);
                else
                    Carry();
            }
            if (hash == Read)
                ReadPaper();
            if (hash == Post && t < .76f)
                PostLetter(t);
            if (hash == Feed && t * state.length >= .95f)
                Scatter(t * state.length);
            else if (toss >= 0)
            {
                foreach (var piece in crumbs)
                    Visible(piece, false);
                toss = -1;
            }
            Visible(folded, hash != Read && (hash == Purchase || carry));
            Visible(open, hash == Read);
            Visible(letter, hash == Post && t < .76f);
            grip.Fit(carry, folded, open, letter);
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        // Adapt the reach to the wooden counter and high mailbox slot without changing the source clips.
        static void Reach(Transform shoulder, Transform hand, Vector3 target, float weight)
        {
            var turn = Quaternion.FromToRotation(hand.position - shoulder.position, target - shoulder.position);
            shoulder.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * shoulder.rotation;
        }

        void Collect(float t)
        {
            Reach(leftArm, left, root.TransformPoint(-.13f, 1.10f, .62f),
                Ease(.2f, .38f, t) * (1 - Ease(.52f, .68f, t)));
            float lift = Ease(.41f, .52f, t);
            float turn = Ease(.53f, .92f, t);
            var held = left.position + root.up * .016f + root.forward * .076f;
            var at = Vector3.Lerp(root.TransformPoint(-.13f, 1.08f, .766f), held, lift);
            at = Vector3.Lerp(at, CarryPosition(), turn);
            folded.SetPositionAndRotation(at, root.rotation *
                Quaternion.Slerp(Quaternion.Euler(90, 0, 0), Quaternion.Euler(0, 90, 20), turn));
        }

        Vector3 CarryPosition() => left.position - root.right * .056f - root.up * .042f;

        void Carry() => folded.SetPositionAndRotation(CarryPosition(), root.rotation * Quaternion.Euler(0, 90, 20));

        void ReadPaper()
        {
            if (!open)
                open = Create("OpenPaper");
            var centre = (left.position + right.position) * .5f;
            var roll = Mathf.Clamp(Vector3.Dot(root.up, right.position - left.position) * 90, -12, 12);
            open.SetPositionAndRotation(centre + root.forward * .082f + root.up * .039f,
                root.rotation * Quaternion.Euler(24, 0, roll));
        }

        void PostLetter(float t)
        {
            if (!letter)
                letter = Create("StampedLetter");
            float aim = Ease(.29f, .56f, t);
            Reach(rightArm, right, root.TransformPoint(.10f, 1.43f, .54f), aim * (1 - Ease(.63f, .76f, t)));
            var orientation = root.rotation * Quaternion.Euler(Mathf.Lerp(6, 90, aim), 0, -8 * (1 - aim));
            var held = right.position + orientation * new Vector3(-.083f, .069f, .012f);
            var slot = root.TransformPoint(.02f, 1.475f, .83f);
            letter.SetPositionAndRotation(Vector3.Lerp(held, slot, Ease(.56f, .75f, t)), orientation);
        }

        // Three handfuls, one burst per forward flick. Each piece follows a short ballistic arc.
        void Scatter(float seconds)
        {
            if (crumbs == null)
            {
                crumbs = new Transform[8];
                var model = MarketHandProps.Resolve(plaza, "Crumb");
                for (int i = 0; i < crumbs.Length; ++i)
                    crumbs[i] = Object.Instantiate(model, root).transform;
            }
            int burst = seconds < 2.4f ? 0 : seconds < 3.92f ? 1 : 2;
            if (toss != burst)
            {
                toss = burst;
                launch = right.position;
            }
            float elapsed = seconds - (burst == 0 ? .95f : burst == 1 ? 2.4f : 3.92f);
            for (int i = 0; i < crumbs.Length; ++i)
            {
                var piece = crumbs[i];
                float time = Mathf.Max(0, elapsed - i * .013f);
                float phase = (i + 3 * burst) * 2.4f;
                var velocity = new Vector3(Mathf.Sin(phase) * 1.08f - .15f, 1.1f + .56f * Mathf.Cos(phase),
                    1.25f + .17f * (i % 5));
                var p = launch + root.rotation * velocity * time + Physics.gravity * (.5f * time * time);
                p.y = Mathf.Max(root.position.y + .025f, p.y);
                piece.position = p;
                piece.localScale = Vector3.one * ((1 - Ease(.76f, 1, time)) * (1 + .21f * Mathf.Sin(phase)));
                Visible(piece, time > 0 && time < 1);
            }
        }
    }
}
