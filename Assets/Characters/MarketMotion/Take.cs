#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    // One id per authored performance, even when several share a blend tree.
    public sealed class Take
    {
#if UNITY_EDITOR
        public const string Folder = "Assets/Characters/MarketMotion/";
        public const string Alba = "Assets/Characters/Neighbours/AlbaAnimated.prefab";
        public const string Bird = "Assets/Characters/Paloma01/Paloma01Animated.prefab";
#endif
        public readonly string id, state, label;
        public readonly int frames;
        public readonly bool cycle;
        public string Name => id.Substring(2);
        public bool Avian => id[0] == 'P';
        public bool Pilot => id == "H.Walk" || id == "P.TakeOff";
#if UNITY_EDITOR
        public string ClipPath => (Pilot ? "Assets/Characters/MotionStudies/" :
            Folder + (Avian ? "Pigeon/" : "Humans/")) + Name + ".anim";
        public string ControllerPath => Controller(Avian);
        public static string Controller(bool bird) => Folder + (bird ? "Pigeon" : "Humans") + ".controller";
        public AnimationClip Clip => AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
#endif

        Take(string id, int frames, bool cycle, string state, string label)
        {
            this.id = id;
            this.label = (Avian ? "Paloma/" : "Humanos/") + label;
            this.frames = frames;
            this.cycle = cycle;
            this.state = "Base Layer." + state;
        }

        public static readonly IReadOnlyList<Take> All = new Take[]
        {
            new("H.Walk", 64, true, "Ground", "Pasos y saltos/Andar"),
            new("P.TakeOff", 48, false, "Flight.TakeOff", "Vuelo/Despegar"),
            new("H.Idle", 312, true, "Ground", "Pasos y saltos/Reposo en la plaza"),
            new("H.Run", 40, true, "Ground", "Pasos y saltos/Correr"),
            new("P.Idle", 252, true, "Ground", "En la plaza/Reposo en el suelo"),
            new("P.Walk", 40, true, "Ground", "En la plaza/Caminar a pasitos"),
            new("P.Fly", 24, true, "Flight.Fly", "Vuelo/Volar aleteando"),
            new("P.Land", 54, false, "Flight.Land", "Vuelo/Aterrizar"),
            new("P.Perch", 240, true, "Observation.Perch", "Observación/Vigilar desde la cornisa"),
            new("P.Glide", 144, true, "Flight.Fly", "Vuelo/Planear"),
            new("P.Hover", 28, true, "Flight.Fly", "Vuelo/Mantenerse en el aire"),
            new("P.BankLeft", 72, false, "Flight.BankLeft", "Vuelo/Virar a la izquierda"),
            new("P.BankRight", 72, false, "Flight.BankRight", "Vuelo/Virar a la derecha"),
            new("P.Scan", 150, false, "Observation.Scan", "Observación/Escudriñar la plaza"),
            new("P.Mark", 60, false, "Observation.Mark", "Observación/Marcar desde un apoyo"),
            new("P.MarkAir", 84, false, "Flight.MarkAir", "Observación/Marcar en vuelo"),
            new("P.Run", 24, true, "Ground", "En la plaza/Correr por el suelo"),
            new("P.Aim", 84, true, "Flight.Aim", "Picado y reacción/Preparar el picado"),
            new("P.Dive", 56, false, "Flight.Dive", "Picado y reacción/Lanzarse en picado"),
            new("P.PullUp", 120, false, "Flight.PullUp", "Picado y reacción/Remontar"),
            new("P.Stunned", 180, false, "Observation.Stunned", "Picado y reacción/Reponerse de un fallo"),
            new("H.Hit", 60, false, "Reactions.Hit", "Reacciones/Recibir un golpe"),
            new("H.Fall", 72, false, "Reactions.Fall", "Reacciones/Caer de espaldas"),
            new("H.Down", 186, true, "Reactions.Down", "Reacciones/Quedar en el suelo"),
            new("H.DodgeLeft", 58, false, "Reactions.DodgeLeft", "Reacciones/Esquivar a la izquierda"),
            new("H.DodgeRight", 58, false, "Reactions.DodgeRight", "Reacciones/Esquivar a la derecha"),
            new("H.Wait", 288, true, "Market.Wait", "Recados/Esperar en la cola"),
            new("H.BuyPaper", 126, false, "Market.BuyPaper", "Recados/Comprar el periódico"),
            new("H.ReadPaper", 228, true, "Market.ReadPaper", "Recados/Leer el periódico"),
            new("H.PostLetter", 108, false, "Market.PostLetter", "Recados/Echar una carta"),
            new("H.SitDown", 66, false, "Bench.SitDown", "En el banco/Sentarse"),
            new("H.Seated", 228, true, "Bench.Seated", "En el banco/Descansar sentado"),
            new("H.Feed", 300, false, "Bench.Feed", "En el banco/Echar migas"),
            new("H.StandUp", 64, false, "Bench.StandUp", "En el banco/Levantarse del banco"),
            new("H.WindowShop", 240, false, "Market.WindowShop", "Recados/Mirar el escaparate"),
            new("H.ChangeOutfit", 180, false, "Market.ChangeOutfit", "Recados/Cambiar de atuendo"),
            new("H.Jump", 62, false, "Gestures.Jump", "Pasos y saltos/Saltar en el sitio"),
            new("H.Wave", 108, false, "Gestures.Wave", "Gestos/Saludar"),
            new("H.Point", 92, false, "Gestures.Point", "Gestos/Señalar"),
            new("H.Celebrate", 86, false, "Gestures.Celebrate", "Gestos/Celebrar"),
            new("H.GetUp", 110, false, "Reactions.GetUp", "Reacciones/Incorporarse"),
            new("H.TakeOff", 48, false, "Flight.TakeOff", "Vuelo de exhibición/Despegar de juguete"),
            new("H.Fly", 96, true, "Flight.Fly", "Vuelo de exhibición/Volar de juguete"),
            new("H.Land", 60, false, "Flight.Land", "Vuelo de exhibición/Aterrizar de juguete"),
            new("P.Peck", 76, false, "Ground actions.Peck", "En la plaza/Picotear dos veces"),
            new("P.Hop", 48, false, "Ground actions.Hop", "En la plaza/Dar un saltito"),
            new("P.Preen", 134, false, "Ground actions.Preen", "En la plaza/Acicalarse el ala"),
            new("P.Ruffle", 84, false, "Ground actions.Ruffle", "En la plaza/Sacudirse"),
            new("P.WindUp", 126, false, "Ground actions.WindUp", "En la plaza/Coger cuerda"),
            new("P.Celebrate", 96, false, "Ground actions.Celebrate", "En la plaza/Celebrar con las alas"),
        };

        public static Take Find(string id) => All.First(v => v.id == id);

        public void Prepare(Animator a)
        {
            a.SetFloat("Speed", Name switch { "Walk" => 1, "Run" => 2, _ => 0 });
            if (Avian)
                a.SetFloat("FlightMode", Name switch { "Glide" => 1, "Hover" => 2, _ => 0 });
        }
    }
}
#endif
