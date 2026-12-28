// #560, part 2: every place since a date that a page made and the party was ever in, that part 1's rule still makes; beside every place known then. No model.
//   dotnet fsi spikes/inner-place-560/after.fsx <from> <out.tsv>      (after dotnet build src/RPGGen.Eval)
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let from, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let one (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let context: Decide.Context =
    { Rng = Rng.seeded 1UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Saved.turns (Path.GetFileName folder, story))
        | Error _ -> [])
    |> Seq.filter (List.isEmpty >> not)
    |> List.ofSeq

/// Does today's build, part 1 with it, still make this place?
let isMade (turn: Saved.Turn) (joint: Location option) isEntered (made: Location) =
    let at = joint |> Option.map (fun place -> Id.location place.Id) |> Option.defaultValue "here"
    let make = CreateLocation { Name = made.Name; Description = made.Description; Visual = "v"; ConnectTo = Some(Place at); WayThere = "on"; WayBack = "back"; PartyEntersNow = isEntered }
    let _, events, _ = Decide.applyOps context { turn.Before with Combat = None } [ make ]
    events |> List.exists _.IsLocationCreated

let rows =
    [ for turns in stories do
          for index, turn in List.indexed turns do
              for event in turn.Page.Events do
                  match event with
                  | LocationCreated made when not (turn.Before.Locations.ContainsKey made.Id) ->
                      let known = turn.Before.Locations
                      let rest = turns |> List.skip index
                      let wait = rest |> List.tryFindIndex (fun later -> later.After.PartyLocation = made.Id)
                      let joint =
                          turn.After.Locations.TryFind made.Id
                          |> Option.bind (fun place -> place.Exits |> List.tryPick (fun way -> known.TryFind way.To))
                      match wait with
                      | Some wait when isMade turn joint (wait = 0) made ->
                          let first = rest[wait]
                          let stay = rest |> List.skip wait |> List.takeWhile (fun later -> later.After.PartyLocation = made.Id) |> List.length
                          let others = known.Values |> Seq.filter (fun place -> Some place.Id <> (joint |> Option.map _.Id)) |> Seq.map _.Name |> String.concat "; "
                          [ turn.Run; turn.Story; string turn.Page.Number; string wait; made.Name
                            joint |> Option.map _.Name |> Option.defaultValue "(none)"
                            string stay; string (rest.Length - wait); others
                            one made.Description; joint |> Option.map (_.Description >> one) |> Option.defaultValue ""
                            one first.Page.Input; one first.Page.Beat; Id.location made.Id
                            string (turn.Page.Events |> List.choose (function LocationCreated place when not (known.ContainsKey place.Id) -> Some place.Id | _ -> None) |> List.findIndex ((=) made.Id))
                            joint |> Option.map (fun place -> Id.location place.Id) |> Option.defaultValue "" ]
                      | _ -> ()
                  | _ -> () ]
    |> List.distinctBy (fun row -> row[4], row[9], row[12])

let pages = stories |> List.concat |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration) |> List.length
printfn "%d stories, %d different turn pages; %d places still made and entered, %d of them on the page itself" stories.Length pages rows.Length (rows |> List.filter (fun row -> row[3] = "0") |> List.length)
File.WriteAllLines(out, "run\tstory\tpage\twait\tinner\touter\tstay\tleft\tothers\tinnerText\touterText\tinput\tbeat\tinnerId\tnth\touterId" :: (rows |> List.map (String.concat "\t")))
