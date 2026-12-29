#if UNITY_EDITOR || DEVELOPMENT_BUILD
using HumanosVsPalomas.MarketMotion;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed partial class MotionRoom
    {
        // Local eye, subject and vertical field of view from the approved review angles.
        // Keep the side-on counter, slot, chair and overhead turns legible at game scale.
        internal sealed class Shot
        {
            public readonly Take Motion;
            public readonly Vector3 Eye, Focus;
            public readonly float Fov;
            public readonly int Poster;
            public readonly string Group, Title;

            public Shot(string id, int poster, Vector3 eye, Vector3 focus, float fov)
            {
                Motion = Take.Find(id);
                Poster = poster;
                Eye = eye;
                Focus = focus;
                Fov = fov;
                var text = Motion.label.Split('/');
                Group = text[1];
                Title = text[2];
            }
        }

        internal static readonly Shot[] Shots =
        {
            new("H.ReadPaper", 38, new(-1.41f, 1.53f, 2.77f), new(-0.001f, 0.924f, 0.037f), 38.8f),
            new("H.BuyPaper", 56, new(-2.78f, 1.65f, -1.08f), new(0.005f, 1.01f, 0.33f), 39f),
            new("H.PostLetter", 43, new(-3.02f, 2.19f, -0.92f), new(-0.016f, 0.931f, 0.313f), 36f),
            new("H.Wait", 190, new(-1.54f, 1.34f, 2.84f), new(-0.004f, 0.887f, 0.008f), 37f),
            new("H.WindowShop", 132, new(2.61f, 1.65f, -1.82f), new(0.011f, 1f, 0.35f), 37.5f),
            new("H.ChangeOutfit", 88, new(-2.99f, 1.58f, -1.24f), new(0f, .97f, .38f), 39f),
            new("H.SitDown", 34, new(2.94f, 1.33f, 1.63f), new(-0.003f, 0.975f, -0.152f), 39.8f),
            new("H.Seated", 110, new(-1.51f, 1.33f, 2.51f), new(0.002f, 0.973f, -0.223f), 36.8f),
            new("H.Feed", 76, new(2.48f, 1.39f, 2.24f), new(0f, 0.936f, 0.32f), 37.6f),
            new("H.StandUp", 42, new(2.94f, 1.33f, 1.63f), new(-0.003f, 0.975f, -0.152f), 39.7f),
            new("H.Idle", 72, new(-1.54f, 1.34f, 2.84f), new(-0.002f, 0.927f, 0.003f), 38.8f),
            new("H.Walk", 1, new(-2.75f, 1.32f, 1.95f), new(-0.004f, 0.887f, 0.003f), 37.4f),
            new("H.Run", 16, new(-2.75f, 1.32f, 1.95f), new(-0.004f, 0.887f, 0.003f), 37.2f),
            new("H.Jump", 30, new(-1.68f, 1.66f, 3.54f), new(-0.005f, 1.07f, 0.01f), 36.1f),
            new("H.Hit", 13, new(-1.54f, 1.34f, 2.84f), new(-0.005f, 0.876f, 0.009f), 36.7f),
            new("H.Fall", 36, new(3.21f, 1.52f, 0.61f), new(0.013f, 0.811f, -0.535f), 40.1f),
            new("H.Down", 1, new(1.98f, 1.68f, -1.44f), new(0.075f, 0.13f, -0.536f), 32.8f),
            new("H.DodgeLeft", 16, new(-1.54f, 1.34f, 2.84f), new(-0.001f, 0.932f, 0.002f), 39.1f),
            new("H.DodgeRight", 16, new(-1.54f, 1.34f, 2.84f), new(-0.001f, 0.932f, 0.002f), 39.1f),
            new("H.GetUp", 51, new(3.21f, 1.52f, 0.61f), new(0.012f, 0.817f, -0.536f), 40.3f),
            new("H.Wave", 42, new(1.75f, 1.93f, 2.83f), new(0.114f, 0.961f, 0.007f), 35.5f),
            new("H.Point", 33, new(-2.51f, 1.51f, 2.11f), new(-0.008f, 0.898f, 0.007f), 36.6f),
            new("H.Celebrate", 29, new(-1.68f, 1.66f, 3.54f), new(-0.004f, 1.084f, 0.009f), 36.5f),
            new("H.TakeOff", 37, new(-2.77f, 1.75f, 2.86f), new(-0.008f, 1.105f, 0.088f), 36.2f),
            new("H.Fly", 24, new(-2.77f, 1.75f, 2.86f), new(0.014f, 1.345f, 0.066f), 31.9f),
            new("H.Land", 32, new(-2.77f, 1.75f, 2.86f), new(-0.007f, 1.112f, 0.087f), 36.5f),
            new("P.Idle", 66, new(-0.647f, 0.322f, 0.602f), new(0f, 0.175f, 0f), 28.2f),
            new("P.Walk", 17, new(-0.762f, 0.284f, 0.381f), new(0f, 0.168f, -0.032f), 29.2f),
            new("P.Run", 7, new(-0.762f, 0.284f, 0.381f), new(-0.002f, 0.153f, -0.031f), 27.2f),
            new("P.Peck", 44, new(-0.831f, 0.338f, 0.332f), new(0.001f, 0.175f, 0.015f), 27.5f),
            new("P.Hop", 21, new(0.448f, 0.478f, 0.991f), new(0.001f, 0.247f, 0.003f), 30.1f),
            new("P.Preen", 32, new(-0.816f, 0.495f, 0.236f), new(0f, 0.17f, 0f), 26.4f),
            new("P.Ruffle", 25, new(-0.594f, 0.382f, 0.853f), new(-0.003f, 0.169f, 0.004f), 23.8f),
            new("P.WindUp", 25, new(-0.647f, 0.322f, 0.602f), new(0f, 0.174f, 0f), 27.9f),
            new("P.Celebrate", 33, new(0.448f, 0.478f, 0.991f), new(0.003f, 0.318f, 0.006f), 38.5f),
            new("P.TakeOff", 8, new(-1.018f, 0.515f, 0.615f), new(-0.007f, 0.239f, 0.004f), 30.1f),
            new("P.Fly", 4, new(-0.78f, 0.508f, 0.966f), new(0.003f, 0.309f, -0.003f), 26.8f),
            new("P.Glide", 81, new(0.31f, 0.865f, -1.024f), new(-0.004f, 0.299f, 0.012f), 23f),
            new("P.Hover", 3, new(-0.78f, 0.508f, 0.966f), new(0.002f, 0.302f, -0.002f), 26.8f),
            new("P.BankLeft", 21, new(0.31f, 0.865f, -1.024f), new(-0.007f, 0.319f, 0.022f), 23f),
            new("P.BankRight", 21, new(0.31f, 0.865f, -1.024f), new(-0.006f, 0.316f, 0.02f), 23f),
            new("P.Land", 19, new(-1.018f, 0.515f, 0.615f), new(-0.013f, 0.212f, 0.008f), 30.1f),
            new("P.Perch", 95, new(0.716f, 0.428f, 0.543f), new(0f, 0.171f, 0f), 26.4f),
            new("P.Scan", 109, new(0.716f, 0.428f, 0.543f), new(0.001f, 0.167f, 0.001f), 25.9f),
            new("P.Mark", 27, new(0.716f, 0.428f, 0.543f), new(0f, 0.171f, 0f), 26.5f),
            new("P.MarkAir", 38, new(-0.36f, 0.598f, 0.971f), new(0.004f, 0.302f, -0.011f), 26.8f),
            new("P.Aim", 36, new(-0.36f, 0.598f, 0.971f), new(0f, 0.266f, -0.001f), 26.8f),
            new("P.Dive", 24, new(-1.143f, 0.459f, 0.379f), new(0f, 0.272f, 0.019f), 25.3f),
            new("P.PullUp", 17, new(-0.78f, 0.508f, 0.966f), new(0.003f, 0.318f, -0.004f), 26.8f),
            new("P.Stunned", 61, new(-0.594f, 0.382f, 0.853f), new(-0.002f, 0.174f, 0.003f), 23.9f),
        };

        // Surveyed places are shared with the actual queues. For walking and flight,
        // follow an example path so that the local action can be judged in motion.
        Pose Blocking(Take motion, float frame)
        {
            if (motion.id == "H.ChangeOutfit")
            {
                var fitting = crowd.Fittings[0];
                return new Pose(PedestrianVisual.Ground(fitting.position), fitting.rotation);
            }
            var stop = motion.Name switch
            {
                "BuyPaper" => Errand.Paper, "PostLetter" => Errand.Post,
                "SitDown" or "Seated" or "Feed" or "StandUp" => Errand.Bench,
                "WindowShop" => Errand.Window,
                _ => Errand.Stroll
            };
            if (stop != Errand.Stroll)
            {
                var line = crowd.Lines[(int)stop];
                bool seat = stop == Errand.Bench;
                return new Pose(PedestrianVisual.Ground(seat ? line.Seat : line.Slot(0)),
                    Quaternion.LookRotation(seat ? -line.Face : line.Face));
            }
            if (motion.Avian && motion.Name is "Perch" or "Scan" or "Mark" or "Stunned")
            {
                var roof = layout.PigeonPerches[0];
                return new Pose(roof.position, roof.rotation);
            }

            var at = new Pose(new Vector3(-.34f, 0, 4.7f), Quaternion.Euler(0, 147, 0));
            float seconds = frame / 60, u = frame / motion.frames;
            if (motion.Avian && motion.state.Contains(".Flight.") && motion.Name is not ("TakeOff" or "Land"))
            {
                float altitude = motion.Name switch
                {
                    "Dive" => 14 - 8.6f * u, "PullUp" => 5.4f + 3.4f * u, "Glide" => 8.6f - 2.1f * u,
                    "Hover" => 6.9f + .65f * u, _ => 7.42f
                };
                float speed = motion.Name switch { "Aim" or "Hover" => 0, "Dive" => 11.5f, _ => 8.7f };
                at.rotation = Quaternion.Euler(0, 164, 0);
                at.position = new Vector3(-1.62f, altitude, 9.26f) + at.forward * (seconds * speed);
            }
            else if (motion.id == "H.Fly")
                at.position += Vector3.up * 1.52f + at.forward * (seconds * 1.55f);
            else
            {
                float speed = motion.id switch
                {
                    "H.Walk" => .93f, "H.Run" => 2.85f, "P.Walk" => .21f, "P.Run" => .58f, _ => 0
                };
                at.position = PedestrianVisual.Ground(at.position + at.forward * (seconds * speed));
            }
            return at;
        }

        void FrameCamera(Transform actor)
        {
            float x = clean ? 0 : Sidebar * Scale / Screen.width;
            float y = clean ? 0 : Footer * Scale / Screen.height;
            lens.rect = new Rect(x, y, 1 - x, 1 - y - (clean ? 0 : Header * Scale / Screen.height));
            var target = Current.Focus;
            var arm = Current.Eye - target;
            float angle = Mathf.Asin(arm.y / arm.magnitude) * Mathf.Rad2Deg;
            float elevation = Mathf.Clamp(angle + pitch, 1, 80);
            float azimuth = Mathf.Atan2(arm.x, arm.z) * Mathf.Rad2Deg + yaw;
            var ray = Quaternion.Euler(-elevation, azimuth, 0) * Vector3.forward;
            var eye = target + ray * (arm.magnitude * zoom);
            eye.y = Mathf.Max(.065f, eye.y);
            lens.transform.SetPositionAndRotation(actor.TransformPoint(eye),
                Quaternion.LookRotation(actor.TransformDirection(target - eye)));
            lens.fieldOfView = Current.Fov * 1.07f * Mathf.Max(1f, 1.25f / lens.aspect);

            // Match the soft reflector of the approval shots. L switches it off
            // to inspect the exact sunlight on the face, hands and wings.
            float size = Current.Motion.Avian ? .53f : 1.75f;
            float strength = Current.Motion.Name switch
            {
                "Feed" or "Seated" or "SitDown" or "StandUp" => .66f,
                "BuyPaper" or "WindowShop" or "ChangeOutfit" => .58f,
                _ => Current.Motion.Avian ? .55f : .36f
            };
            fill.transform.position = actor.TransformPoint(target + ray * size + Vector3.up * (size * .38f));
            fill.range = size * 2.35f;
            fill.intensity = size * size * strength;
        }
    }
}
#endif
