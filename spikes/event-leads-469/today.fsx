// How often a further event's lead can reach the party today (#469, docs/design/way-on.md): every saved story of 20 turn
// pages or more with an act-1 event at a place that is not the start. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-leads-469/today.fsx <runs folder> [<scenario prefix>]
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let placeOf (arc: Arc) (beat: Beat) : LocationId option =
    beat.Needs
    |> List.tryPick (fun key ->
        match StoryArc.tryCast key arc |> Option.bind _.Bound with
        | Some(EntityRef.Location place, _) -> Some place
        | _ -> None)

type Row = { Aim: bool; Noted: bool; Earned: bool; Own: int; Other: int; Anywhere: int }

let stories =
    [ for run in Directory.GetDirectories fsi.CommandLineArgs[1] do
          let file = Path.Combine(run, "pages.jsonl")

          // Long story runs only; a file of another shape, or of an older build, is left out.
          if File.Exists file && (File.ReadLines file |> Seq.truncate 21 |> Seq.length) = 21 then
              match (try Images.readSet file |> Result.toOption with _ -> None) with
              | Some found ->
                  for scenario, _, pages in found do
                      let wanted =
                          fsi.CommandLineArgs.Length < 3 || (string scenario).StartsWith fsi.CommandLineArgs[2]

                      if wanted && Seq.length pages >= 21 then
                          yield List.ofSeq pages
              | None -> () ]

let rows =
    stories
    |> List.collect (fun pages ->
        let worlds =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.tail

        match (List.last worlds).Arc with
        | None -> []
        | Some arc ->
            let start = worlds.Head.PartyLocation

            [ for beat in arc.Beats do
                  match placeOf arc beat with
                  | Some place when beat.Act = 1 && place <> start ->
                      let secrets = worlds |> List.choose (fun world -> StoryArc.secretOf world.Notebook beat)

                      let sites =
                          [ for route in beat.Routes do
                                match route.Via |> Option.bind (fun key -> StoryArc.tryCast key arc) with
                                | None -> yield 2
                                | Some entry ->
                                    match entry.Bound with
                                    | Some(EntityRef.Location at, _) when at = place -> yield 0
                                    | _ -> yield 1 ]

                      yield
                          { Aim = worlds |> List.exists (fun world -> StoryArc.aim world |> Option.exists (fun aim -> aim.Key = beat.Key))
                            Noted = not secrets.IsEmpty
                            Earned = secrets |> List.exists _.EarnedOn.IsSome
                            Own = sites |> List.filter ((=) 0) |> List.length
                            Other = sites |> List.filter ((=) 1) |> List.length
                            Anywhere = sites |> List.filter ((=) 2) |> List.length }
                  | _ -> () ])

let count test = rows |> List.filter test |> List.length
let total pick = rows |> List.sumBy pick
printfn $"distinct places per story {float (rows |> List.length) / float (max 1 stories.Length):F1}"
printfn $"stories {stories.Length}; events of act 1 at a place that is not the start: {rows.Length}"
printfn $"ever the aim {count _.Aim}; ever in the notebook {count _.Noted}; earned {count _.Earned}"
printfn $"their clues: at the event's own place {total _.Own}, on somebody or something else {total _.Other}, anywhere {total _.Anywhere}"
