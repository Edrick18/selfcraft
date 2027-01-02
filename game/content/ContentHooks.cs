using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;

// Die Spielseite der Inhaltspakete (docs/BEREICHE.md). Jedes Paket hat hier drei leere Haken als partial-Methoden. Ein Helfer schreibt, was er braucht, in seine
// eigene Datei game/content/<Name>.cs; diese Datei bleibt, wie sie ist. Was nicht geschrieben ist, gibt es im Bau nicht.
//
//   <Name>News    eine Nachricht des Pakets ist angekommen (GameSession), etwa um ein Fenster zu öffnen
//   <Name>Click   rechte Maustaste mit <held>, auf das Wesen <creature> oder den Block <hit> oder ins Leere (PlayerController); done = true: erledigt. Die Taste
//                 wiederholt, solange sie gehalten wird; wer nur einmal je Druck will, setzt _placeTimer = 1e9
//   <Name>Steps   Schritte für den Probelauf, je (Name, Lauf); Fotos ab ContentPack.FirstProbe

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private void ContentNews(ContentMsg msg)
        {
            switch (msg.Pack)
            {
                case ContentId.Trade: TradeNews(msg); break;
                case ContentId.Riding: RidingNews(msg); break;
                case ContentId.Wildlife: WildlifeNews(msg); break;
                case ContentId.Tools: ToolsNews(msg); break;
                case ContentId.Water: WaterNews(msg); break;
                case ContentId.Orchard: OrchardNews(msg); break;
                case ContentId.Ores: OresNews(msg); break;
                case ContentId.Chemistry: ChemistryNews(msg); break;
                case ContentId.Blasting: BlastingNews(msg); break;
                case ContentId.Clothing: ClothingNews(msg); break;
                case ContentId.Weather: WeatherNews(msg); break;
                case ContentId.Chests: ChestsNews(msg); break;
                case ContentId.Forage: ForageNews(msg); break;
                case ContentId.Writing: WritingNews(msg); break;
                case ContentId.Thrown: ThrownNews(msg); break;
                case ContentId.Protection: ProtectionNews(msg); break;
                case ContentId.Explore: ExploreNews(msg); break;
                case ContentId.Classes: ClassesNews(msg); break;
                case ContentId.Modes: ModesNews(msg); break;
                case ContentId.Handcraft: HandcraftNews(msg); break;
                case ContentId.Animals: AnimalsNews(msg); break;
                case ContentId.Leisure: LeisureNews(msg); break;
                case ContentId.Music: MusicNews(msg); break;
                case ContentId.Games: GamesNews(msg); break;
            }
        }

        partial void TradeNews(ContentMsg msg);
        partial void GamesNews(ContentMsg msg);
        partial void HandcraftNews(ContentMsg msg);
        partial void RidingNews(ContentMsg msg);
        partial void WildlifeNews(ContentMsg msg);
        partial void ToolsNews(ContentMsg msg);
        partial void WaterNews(ContentMsg msg);
        partial void OrchardNews(ContentMsg msg);
        partial void OresNews(ContentMsg msg);
        partial void ChemistryNews(ContentMsg msg);
        partial void BlastingNews(ContentMsg msg);
        partial void ClothingNews(ContentMsg msg);
        partial void WeatherNews(ContentMsg msg);
        partial void ChestsNews(ContentMsg msg);
        partial void ForageNews(ContentMsg msg);
        partial void WritingNews(ContentMsg msg);
        partial void ThrownNews(ContentMsg msg);
        partial void ProtectionNews(ContentMsg msg);
        partial void ExploreNews(ContentMsg msg);
        partial void ClassesNews(ContentMsg msg);
        partial void ModesNews(ContentMsg msg);
        partial void AnimalsNews(ContentMsg msg);
        partial void LeisureNews(ContentMsg msg);
    }

    public partial class Probe
    {
        private List<(string Step, Func<GameSession, Task> Run)> ContentSteps()
        {
            var steps = new List<(string Step, Func<GameSession, Task> Run)>();
            TradeSteps(steps);
            RidingSteps(steps);
            WildlifeSteps(steps);
            ToolsSteps(steps);
            WaterSteps(steps);
            OrchardSteps(steps);
            OresSteps(steps);
            ChemistrySteps(steps);
            BlastingSteps(steps);
            ClothingSteps(steps);
            WeatherSteps(steps);
            ChestsSteps(steps);
            ForageSteps(steps);
            WritingSteps(steps);
            DecoTrophySteps(steps); // Paket Deko
            ThrownSteps(steps);
            ProtectionSteps(steps);
            ExploreSteps(steps);
            ClassesSteps(steps);
            ModesSteps(steps);
            ShelfSteps(steps); // Paket Deco: Regale, Decken, Schmuck
            AnimalsSteps(steps); // Tiere und Boote
            MusicSteps(steps); // Instrumente, Plattenspieler, Glocke
            return steps;
        }

        partial void TradeSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void RidingSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void WildlifeSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ToolsSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void WaterSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void OrchardSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void OresSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ChemistrySteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void BlastingSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ClothingSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void WeatherSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ChestsSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ForageSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void WritingSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void DecoTrophySteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ThrownSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ProtectionSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ExploreSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ClassesSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ModesSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void ShelfSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void AnimalsSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
        partial void MusicSteps(List<(string Step, Func<GameSession, Task> Run)> steps);
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        private bool ContentClick(ItemStack held, int? creature, RayHit? hit)
        {
            bool done = false;
            if (SpansClick(held, creature, hit)) return true; // Brücken, Seilbahn, Wurfhaken (game/content/Spans.cs)
            if (BalloonClick(held, creature, hit)) return true; // Heißluftballon (game/content/Travel.cs)
            if (KilnClick(held, creature, hit)) return true; // Töpferscheibe, Glasmacherpfeife (game/content/Kiln.cs)
            if (MusicClick(held, creature, hit)) return true; // Instrumente, Plattenspieler, Glocke (game/content/Music.cs)
            if (GamesClick(held, creature, hit)) return true; // Bretter, Kegelbahn, Tafel (game/content/Games.cs)
            TradeClick(held, creature, hit, ref done);
            RidingClick(held, creature, hit, ref done);
            WildlifeClick(held, creature, hit, ref done);
            ToolsClick(held, creature, hit, ref done);
            WaterClick(held, creature, hit, ref done);
            OrchardClick(held, creature, hit, ref done);
            OresClick(held, creature, hit, ref done);
            ChemistryClick(held, creature, hit, ref done);
            BlastingClick(held, creature, hit, ref done);
            ClothingClick(held, creature, hit, ref done);
            WeatherClick(held, creature, hit, ref done);
            ChestsClick(held, creature, hit, ref done);
            ForageClick(held, creature, hit, ref done);
            WritingClick(held, creature, hit, ref done);
            ThrownClick(held, creature, hit, ref done);
            ProtectionClick(held, creature, hit, ref done);
            ExploreClick(held, creature, hit, ref done);
            ClassesClick(held, creature, hit, ref done);
            ModesClick(held, creature, hit, ref done);
            WallClick(held, creature, hit, ref done); // Paket Timberwork: Auflagen (game/content/Walls.cs)
            HomewareClick(held, creature, hit, ref done); // Trageseile
            if (!done) HandcraftClick(held, creature, hit, ref done); // freie Stützbalken
            GardenClick(held, creature, hit, ref done); // Hecken, Schalung, Rankgitter
            AnimalsClick(held, creature, hit, ref done); // Tiere und Boote
            LeisureClick(held, creature, hit, ref done); // Glasbecken, Schnee, Springbrunnen
            PantryClick(held, creature, hit, ref done); // Kaffee, Kakao, Zucker, Essig
            DyeingClick(held, creature, hit, ref done); // Färben, Seide, Seife
            return done;
        }

        partial void TradeClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void RidingClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void WildlifeClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ToolsClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void WaterClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void OrchardClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void OresClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ChemistryClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void BlastingClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ClothingClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void WeatherClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ChestsClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ForageClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void WritingClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ThrownClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ProtectionClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ExploreClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ClassesClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void ModesClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void WallClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void HomewareClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void HandcraftClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void GardenClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void AnimalsClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void LeisureClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void PantryClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
        partial void DyeingClick(ItemStack held, int? creature, RayHit? hit, ref bool done);
    }
}
