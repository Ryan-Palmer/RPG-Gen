/// Chooses the saved stories of #275's last test by code (docs/design/set-pieces.md section 14) and freezes them in
/// evals/setpieces/spines.json: 24 for the test, then 8 to tune the wording on. A story is left out when a place of its
/// spine that is not in the world yet has the description of a place #275 has asked about, or of a story before it, or
/// when its set has a third of its stories from the same world already.
/// A record: it needs the build and the sets of the branch claude/set-pieces-275-929136, which are not in v2.
/// Run once from the checkout's root, after a build: dotnet fsi spikes/setpieces-275/spines.fsx <runs folder>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]

/// The runs of each set, in order. None is named in section 13.
let sets =
    [ "test",
      24,
      [ "20261224-082511-386-new-s1"
        "20261224-085255-386-new-s2"
        "20261224-085305-386-new-s3"
        "20261223-172227-325-dev-new"
        "20261223-150441-281-dev-new"
        "20261223-145024-281-dev-head"
        "20261223-095123-286-c2-new"
        "20261224-025855-400-head"
        "20261224-395b-seen-new" ]
      "tune",
      8,
      [ "20261224-040643-406-dev-head-s1"
        "20261224-045449-406-dev-head-s2"
        "20261224-051524-406-dev-head-s3"
        "20261224-041224-406-dev-new-s1"
        "20261224-045457-406-dev-new-s2"
        "20261224-051539-406-dev-new-s3"
        "20261223-095107-286-c2-head"
        "20261224-065934-400-tune2" ] ]

/// A description's words, to compare: no case, punctuation or articles.
let wordsOf (text: string) =
    text.ToLowerInvariant()
    |> String.map (fun letter -> if Char.IsLetterOrDigit letter then letter else ' ')
    |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (fun word -> not (List.contains word [ "a"; "an"; "the" ]))
    |> String.concat " "

let asked =
    [ for file in [ "places"; "places-new" ] do
          use places = JsonDocument.Parse(File.ReadAllText $"evals/setpieces/{file}.json")

          for place in places.RootElement.EnumerateArray() do
              wordsOf (string (place.GetProperty "Role")) ]
    |> Set.ofList

/// A run's stories with a spine: the name, and its places not in the world yet.
let spines (run: string) =
    RescoreCommand.savedPages (Path.Combine(runs, run))
    |> Result.defaultWith failwith
    |> List.filter (_.Page >> _.Number >> (=) 0)
    |> List.choose (fun saved ->
        saved.Page.Events
        |> List.tryPick (function
            | ArcDrafted arc -> Some arc
            | _ -> None)
        |> Option.map (fun arc ->
            $"{saved.Scenario}-s{saved.Seed}",
            (Evolve.fold Evolve.empty saved.Page.Events).Bible.Title,
            [ for entry in arc.Cast do
                  if entry.Kind = CastPlace && entry.Bound.IsNone then
                      wordsOf entry.Role ]))
    |> List.sortBy (fun (story, _, _) -> story)

let chosen, _ =
    (([], asked), sets)
    ||> List.fold (fun (chosen, seen) (set, count, from) ->
        let kept, seen =
            ((([]: {| Set: string; Run: string; Story: string; World: string |} list), seen), [ for run in from do yield! spines run |> List.map (fun (story, world, words) -> run, story, world, words) ])
            ||> List.fold (fun (kept, seen) (run, story, world, words) ->
                let same = kept |> List.filter (fun item -> item.World = world) |> List.length

                // A third of the set from each of the three worlds, rounded up.
                if List.length kept = count || 3 * same >= count || words |> List.exists (fun text -> Set.contains text seen) then
                    kept, seen
                else
                    List.append kept [ {| Set = set; Run = run; Story = story; World = world |} ], Set.union seen (Set.ofList words))

        chosen @ kept, seen)

for set, count in chosen |> List.countBy _.Set do
    printfn $"{set}: {count}"

for run, count in chosen |> List.countBy _.Run do
    printfn $"  {run}: {count}"

for world, count in chosen |> List.countBy (fun item -> item.Set, item.World) do
    printfn $"  {world}: {count}"

let lines = chosen |> List.map (fun item -> "  " + JsonSerializer.Serialize item)
File.WriteAllText("evals/setpieces/spines.json", "[\n" + String.concat ",\n" lines + "\n]\n")
