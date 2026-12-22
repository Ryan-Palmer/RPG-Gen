// Runs only on branch claude/chained-checks-262-f37789 (parked): it calls SideQuestions.askLink.
// #262 run 0: the link question on fourteen lines that are in neither chained set, with the two steps written by hand. Prints
// each option order's odds, what they add up to (how much of the first token the answer words take) and the answer.
// NEEDS THE GPU (Gemma in LM Studio): ask first. Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/chained-262/probe.fsx [--dry]     (--dry prints the questions and calls no model)
#load "../refs.fsx"

open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let check skill = Check("", SkillCheck skill, Medium, Normal, None)
let strike = Attack(CharacterId "wolf", None)
let mira, bram = "mira", "bram"

/// The wanted answer, the player's words, then each step: who, what, and its kind.
let lines =
    [ "HELPED",
      "Bram sings to calm the wolf so that Mira can creep past it.",
      (bram, "sings to calm the wolf", check AnimalHandling),
      (mira, "creeps past the wolf", check Stealth)
      "HELPED",
      "Mira studies the knots, then unties them.",
      (mira, "studies the knots", check Investigation),
      (mira, "unties the knots", check SleightOfHand)
      "HELPED",
      "Bram holds the rope steady and Mira climbs it.",
      (bram, "holds the rope steady", check Athletics),
      (mira, "climbs the rope", check Athletics)
      "REQUIRES",
      "Mira digs up the buried box and opens its lock.",
      (mira, "digs up the buried box", check Athletics),
      (mira, "opens the lock of the box", check SleightOfHand)
      "REQUIRES",
      "Bram jumps the gap and pulls the lever on the other side.",
      (bram, "jumps the gap", check Athletics),
      (bram, "pulls the heavy lever on the other side", check Athletics)
      "REQUIRES",
      "Bram drags the chest out of the surf and Mira forces its lid.",
      (bram, "drags the chest out of the surf", check Athletics),
      (mira, "forces the lid of the chest", check Athletics)
      "REQUIRES",
      "Mira looks for a loose board and Bram pulls it up.",
      (mira, "looks for a loose board", check Investigation),
      (bram, "pulls up the loose board", check Athletics)
      "REQUIRES",
      "Bram throws a coin up and Mira knocks it aside with a pebble.",
      (bram, "throws a coin up", check Athletics),
      (mira, "hits the spinning coin with a pebble", check SleightOfHand)
      "HELPED",
      "Mira tells the captain a joke, then asks him to lower the fare.",
      (mira, "tells the captain a joke", check Performance),
      (mira, "asks for a lower fare", check Persuasion)
      "THING",
      "Bram throws a pot into the air and Mira hits it with her dagger.",
      (bram, "throws a pot into the air", check Athletics),
      (mira, "throws her dagger at the pot", strike)
      "THING",
      "Mira kicks a lantern off the shelf and swings at it as it falls.",
      (mira, "kicks a lantern off the shelf", check Athletics),
      (mira, "swings at the falling lantern", strike)
      "APART",
      "Mira throws sand in the wolf's face, then stabs the wolf.",
      (mira, "throws sand in the wolf's face", check SleightOfHand),
      (mira, "stabs the wolf", strike)
      "APART",
      "Mira listens at the hatch while Bram studies the old map.",
      (mira, "listens at the hatch", check Perception),
      (bram, "studies the old map", check History)
      "APART",
      "Bram swims out to the buoy, then tells the wolf's tracks apart from a dog's.",
      (bram, "swims out to the buoy", check Athletics),
      (bram, "tells wolf tracks from dog tracks", check Survival) ]

let dry = fsi.CommandLineArgs |> Array.contains "--dry"
let world = Fixtures.world "compass-beach"
let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let act (who, intent, kind) : PlannedAction =
    { Actor = CharacterId who
      Intent = intent
      Kind = kind }

if not dry then
    (ModelGuard.detect "before the probe").Result |> ignore

for wanted, input, first, second in lines do
    let first, second = act first, act second

    if dry then
        let step (action: PlannedAction) = $"{Slice.name world action.Actor}: {action.Intent}"

        QuestionPrompts.linkOptions second.Kind.IsAttack
        |> QuestionPrompts.linkQuestion input (step first) (step second)
        |> printfn "want %s\n%s\n" wanted
    else
        let odds, answer, _ =
            (SideQuestions.askLink engine world input first second CancellationToken.None).Result

        let mark = if answer = Some wanted then "ok  " else "MISS"
        printfn "%s want %-8s got %-8s %s" mark wanted (answer |> Option.defaultValue "unclear") input

        for order in odds do
            match order with
            | None -> printfn "       no odds"
            | Some found ->
                let each =
                    found |> Map.toList |> List.map (fun (word, share) -> $"{word} {share:F2}") |> String.concat ", "

                printfn "       %s  (sum %.2f)" each (found.Values |> Seq.sum)
