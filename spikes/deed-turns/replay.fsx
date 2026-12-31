/// Mark 2 of docs/design/deed-turns.md: the saved moments through the new rules (`Deeds`), with a blind reader's labels as the
/// question's answers. Numbers only on the screen. No model.
/// dotnet fsi spikes/deed-turns/replay.fsx <events file, numbered> <labels file> <folder> ...
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

let events =
    [ for found in Regex.Matches(File.ReadAllText(args[0]).Replace("\r", ""), @"(?m)^(\d+)\. EVENT (.*)$") ->
          int found.Groups[1].Value, found.Groups[2].Value.Trim() ]
    |> List.filter (snd >> (<>) "")

/// What the heroes did, the page on which, and whether it came off.
let labels =
    [ for found in Regex.Matches(File.ReadAllText args[1], @"(?m)^(\d+) \| A (\w+) \| B (\S+) \| C (\S+)") ->
          int found.Groups[1].Value, (found.Groups[2].Value, found.Groups[3].Value, found.Groups[4].Value) ]
    |> Map.ofList

let read (folder: DirectoryInfo) : Page list list =
    try
        match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
        | Ok story -> [ story.Pages ]
        | Error _ ->
            RPGGen.Eval.StoryJudge.readStories folder.FullName |> Result.defaultValue [] |> List.map (fun story -> List.ofSeq story.Pages)
    with _ -> []

let stories =
    [ for root in args[2..] do
          for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
              yield! read (DirectoryInfo(Path.GetDirectoryName file)) ]
    |> List.filter (fun pages -> pages.Length > 1)

/// The world as it would stand with the act still open.
let reopened (act: int) (moment: OpenMoment) faced (world: World) =
    { world with
        Moment = Some moment
        Faced = faced
        Arc =
            world.Arc
            |> Option.map (fun arc ->
                { arc with
                    Closed = None
                    Acts =
                        arc.Acts
                        |> List.map (fun one ->
                            if one.Number = act then { one with Ended = None }
                            elif one.Number > act then { one with Began = None; Ended = None }
                            else one) }) }

let play (pages: Page array) (worlds: World array) at (beat: Beat) (label: string, on: string, cameOff: string) =
    let moment = { Act = beat.Act; Beat = beat.Key; Page = pages[at].Number; Place = worlds[at].PartyLocation }
    let isLast = worlds[at].Arc.Value.Acts |> List.forall (fun act -> act.Number <= beat.Act)
    let deedOn = if on.StartsWith "+" then Some(int on) else None

    let rec from step faced =
        if step > 3 || at + step >= pages.Length then
            let world = reopened beat.Act moment faced worlds[min (at + step - 1) (pages.Length - 1)]
            "open", (StoryArc.aim world |> Option.map _.Key) = Some beat.Key
        else
            let page = pages[at + step]
            let before = reopened beat.Act moment faced worlds[at + step - 1]

            let met =
                match deedOn with
                | Some number when number = step && label = "DEED" || deedOn = Some step && label = "LOOK" && cameOff <> "-" ->
                    [ Faced.Deed(before.Party.Head, "", None, cameOff.StartsWith "YES" || cameOff.StartsWith "PART") ]
                | _ -> []

            match Deeds.verdict before page.Number beat.Act false met with
            | Some { End = Some ending } -> $"%A{ending}", true
            | verdict ->
                let faced = faced @ (verdict |> Option.map (fun one -> one.Met |> List.map (fun how -> beat.Act, page.Number, how)) |> Option.defaultValue [])
                let after = reopened beat.Act moment faced worlds[at + step]

                match Deeds.without after page.Number with
                | MomentFaced(_, _, how) :: _ -> $"%A{how}", true
                | _ -> from (step + 1) faced

    isLast, from 1 []

let found =
    [ for pages in stories do
          let pages = Array.ofList pages
          let worlds = Pacing.worldsOf (List.ofArray pages) |> Array.ofList

          match worlds[worlds.Length - 1].Arc with
          | None -> ()
          | Some arc ->
              for index in 1 .. pages.Length - 1 do
                  for event in Evolve.pageEvents pages[index] do
                      match event with
                      | BeatReached(key, _) ->
                          match StoryArc.tryBeat key arc with
                          | Some beat when beat.Turn ->
                              match events |> List.tryFind (fun (_, words) -> beat.What.StartsWith words) with
                              | Some(number, _) when labels.ContainsKey number && index + 1 < pages.Length ->
                                  yield number, play pages worlds index beat labels[number]
                              | _ -> ()
                          | _ -> ()
                      | _ -> () ]
    |> List.distinctBy fst

printfn "moments with a label found: %d of %d" found.Length labels.Count

for (label, isLast, ending), group in found |> List.groupBy (fun (number, (isLast, (ending, _))) -> (let (label, _, came) = labels[number] in $"{label} {came}"), isLast, ending) do
    let act = if isLast then "last act" else "earlier"
    printfn "  %-10s %-8s -> %-12s %d   %A" label act ending group.Length (group |> List.map fst)

printfn "open ones that still lead there: %d of %d" (found |> List.filter (fun (_, (_, (ending, leads))) -> ending = "open" && leads) |> List.length) (found |> List.filter (fun (_, (_, (ending, _))) -> ending = "open") |> List.length)
