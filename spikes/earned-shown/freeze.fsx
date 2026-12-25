// #380, a proof (docs/design/earned-shown.md), step P: the starts, frozen. A truth that a story earned with nobody there who
// could talk, and what the proof writer may know of that moment. No model.
//   dotnet fsi spikes/earned-shown/freeze.fsx      writes smoke.json (3), a.json (40) and b.json (40, for the one rewording)
// Needs the build of `claude/truth-380-next`, where a beat has a truth of its own. Run once, on 25 December.
#load "../earned-507/rows.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let here = __SOURCE_DIRECTORY__
let seen = File.ReadAllLines(Path.Combine(here, "seen.txt")) |> Set.ofArray

/// The words of a truth that say what it is about, cut short so that "smuggler" and "smuggling" are one.
let words (truth: string) =
    let common =
        Set.ofList
            [ "that"; "with"; "from"; "into"; "used"; "being"; "actually"; "just"; "sound"; "rhythmic"; "something"; "ancient"
              "stolen"; "which"; "were"; "have"; "their"; "more"; "than"; "local"; "broken"; "using" ]

    Regex.Matches(truth.ToLowerInvariant(), "[a-z]{4,}")
    |> Seq.map _.Value
    |> Seq.filter (common.Contains >> not)
    |> Seq.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofSeq

/// Do two truths say nearly the same? At least 4 in 10 of the shorter one's words are in the other.
let alike (one: string) (other: string) =
    let first, second = words one, words other
    let least = min first.Count second.Count
    least > 0 && float (Set.intersect first second).Count / float least >= 0.4

let starts =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let run = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(run, "20261220") >= 0 && Char.IsDigit run[0] && File.Exists file then
              for _, story, pages in Images.readSet file |> Result.defaultValue [] do
                  match (try Some(Pacing.worldsOf pages) with _ -> None) with
                  | None -> ()
                  | Some worlds ->
                      let final = List.last worlds
                      let beats = final.Arc |> Option.map _.Beats |> Option.defaultValue []
                      let causes = beats |> List.choose (fun beat -> beat.Truth)
                      let leads = beats |> List.filter _.Truth.IsNone |> List.map _.Lead

                      for secret in final.Notebook.Secrets do
                          match secret.EarnedOn with
                          | Some earned when
                              earned > 0
                              && earned < pages.Length
                              && worlds[earned].Combat.IsNone
                              && not (List.contains secret.Truth leads)
                              ->
                              let world = worlds[earned]
                              let players = PlayersView.world (List.truncate (earned + 1) pages) world

                              if (Asked.company players).IsEmpty then
                                  let place = world.Locations[world.PartyLocation]
                                  let named test =
                                      [ for person in world.Characters.Values do
                                            if test person then
                                                person.Name ]

                                  {| Run = run
                                     Story = string story
                                     Page = earned
                                     World = pages[0].Narration
                                     IsCause = List.contains secret.Truth causes
                                     Truth = secret.Truth
                                     Clues = secret.Clues |> List.map _.Text
                                     Genre = world.Bible.Genre
                                     Tone = world.Bible.Tone
                                     Place = place.Name
                                     Things = World.itemsAt world.PartyLocation world |> List.map _.Name |> List.distinct
                                     Heroes = named (fun person -> List.contains person.Id world.Party)
                                     Here =
                                      named (fun person ->
                                          person.Location = world.PartyLocation
                                          && person.Life <> Dead
                                          && not (List.contains person.Id world.Party))
                                     Away =
                                      named (fun person ->
                                          (person.Location <> world.PartyLocation || person.Life = Dead)
                                          && not (List.contains person.Id world.Party))
                                     Input = pages[earned].Input
                                     Narration = pages[earned].Narration |}
                          | _ -> () ]
    |> List.distinctBy _.Truth

let rng = Random 380
let mixed = starts |> List.sortBy (fun _ -> rng.Next())
let smoke = mixed |> List.filter (fun start -> seen.Contains start.Truth) |> List.truncate 3

/// One of each group of truths that say nearly the same, none like one of the smoke starts.
let unlike =
    (([], mixed |> List.filter (fun start -> not (seen.Contains start.Truth)) |> List.sortByDescending (fun start -> start.IsCause))
     ||> List.fold (fun kept start ->
         if (smoke @ kept |> List.exists (fun held -> alike held.Truth start.Truth)) then kept else start :: kept))
    |> List.rev

let causes, plotters = unlike |> List.partition (fun start -> start.IsCause)
let half = (causes.Length + 1) / 2
let setA = List.truncate half causes @ List.truncate (40 - half) plotters
let restCauses = List.skip half causes
let setB = restCauses @ (plotters |> List.skip (40 - half) |> List.truncate (40 - restCauses.Length))

printfn $"{starts.Length} starts, {unlike.Length} unlike ({causes.Length} causes); a {setA.Length}, b {setB.Length}"
printfn $"""things at the place, a: {setA |> List.countBy (fun start -> start.Things.Length) |> List.sort}; clues {setA |> List.countBy _.Clues.Length |> List.sort}"""

for name, set in [ "smoke", smoke; "a", setA; "b", setB ] do
    let mixed = set |> List.sortBy (fun _ -> rng.Next()) |> List.mapi (fun index start -> {| Id = $"{name}{index + 1:D2}"; Start = start |})
    File.WriteAllText(Path.Combine(here, $"{name}.json"), JsonSerializer.Serialize(mixed, JsonSerializerOptions(WriteIndented = true)))
