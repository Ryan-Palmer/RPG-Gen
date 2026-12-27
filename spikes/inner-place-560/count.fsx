// #560: places that a page made and the party went into, beside a known place; what waited at the known one, and for how long. No model.
//   dotnet fsi spikes/inner-place-560/count.fsx <from> <out.tsv>      (after dotnet build src/RPGGen.Eval)
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let from, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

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

/// Words of a name that say what it is, without the small ones.
let words (name: string) =
    Regex.Matches(name.ToLowerInvariant(), "[a-z]{3,}") |> Seq.map _.Value |> Seq.except [ "the"; "and"; "old" ] |> Set.ofSeq

let inside = Regex(@"\b(?:inside|interior|within|inner|entrance|threshold|doorway|mouth|edge|foot|base|floor|corner|back room|upstairs|cellar|hall|chamber|depths|bottom|top|yard)\b", RegexOptions.IgnoreCase)
let one (text: string) = Regex.Replace(text, @"\s+", " ")

let rows =
    [ for turns in stories do
          for index, turn in List.indexed turns do
              for event in turn.Page.Events do
                  match event with
                  | LocationCreated made ->
                      let known = turn.Before.Locations
                      let joint =
                          turn.After.Locations.TryFind made.Id
                          |> Option.bind (fun place -> place.Exits |> List.tryPick (fun way -> known.TryFind way.To))
                      let isEntered = turn.After.PartyLocation = made.Id
                      match joint with
                      | Some outer when isEntered && not (known.ContainsKey made.Id) ->
                          // The pages from this one on, until the party is somewhere else.
                          let stay = turns |> List.skip index |> List.takeWhile (fun later -> later.After.PartyLocation = made.Id)
                          let next = turns |> List.skip (index + stay.Length) |> List.tryHead |> Option.map (fun later -> if later.After.PartyLocation = outer.Id then "back" else "on") |> Option.defaultValue "end"
                          let world = turn.After
                          let atOuter = { world with PartyLocation = outer.Id }
                          let beats = StoryArc.atParty atOuter |> List.length
                          let jobs = world.Hooks |> List.filter (fun hook -> World.isOpenJob world hook && hook.Place |> Option.exists (fun place -> place.At = outer.Id)) |> List.length
                          let people = World.present atOuter |> List.filter (fun person -> not (List.contains person.Id world.Party)) |> List.map _.Name
                          let clues =
                              world.Notebook.Secrets
                              |> List.sumBy (fun secret -> secret.Clues |> List.filter (fun clue -> clue.FoundOn.IsNone && clue.Site = AtPlace outer.Id) |> List.length)
                          let way toward (place: Location) = place.Exits |> List.tryFind (fun way -> way.To = toward) |> Option.map _.Label |> Option.defaultValue ""
                          let there, back = way made.Id turn.After.Locations[outer.Id], way outer.Id turn.After.Locations[made.Id]
                          let inName = not (Set.intersect (words made.Name) (words outer.Name)).IsEmpty
                          let inText = one(made.Description).ToLowerInvariant().Contains(outer.Name.ToLowerInvariant().Replace("the ", ""))
                          let signs =
                              [ inName, "name"
                                inText, "text"
                                inside.IsMatch made.Name, "word"
                                (inside.IsMatch(there + " " + back) || Regex.IsMatch(there + " " + back, @"\b(?:out|outside|into|through)\b")), "way" ]
                              |> List.filter fst
                              |> List.map snd
                              |> String.concat "+"
                          [ turn.Run; turn.Story; string turn.Page.Number; outer.Name; made.Name; signs; string stay.Length; next; string beats; string jobs; string clues; String.concat ", " people; there; back; one made.Description; one outer.Description; one turn.Page.Input; one turn.Page.Beat ]
                      | _ -> ()
                  | _ -> () ]
    // The same page may be saved in more than one run.
    |> List.distinctBy (fun row -> row[4], row[14], row[17])

let pages = stories |> List.concat |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration) |> List.length
printfn "%d stories, %d different turn pages; %d new places entered on the page that made them" stories.Length pages rows.Length
for signs, some in rows |> List.groupBy (fun row -> row[5]) |> List.sortByDescending (snd >> List.length) do printfn "%4d  %s" some.Length (if signs = "" then "(no sign)" else signs)
let count name find = printfn "%s: %d places, %d pages in them" name (rows |> List.filter find |> List.length) (rows |> List.filter find |> List.sumBy (fun row -> int row[6]))
count "all" (fun _ -> true)
count "an event waits outside" (fun row -> row[8] <> "0")
count "an open job outside" (fun row -> row[9] <> "0")
count "a clue outside" (fun row -> row[10] <> "0")
count "somebody outside" (fun row -> row[11] <> "")
File.WriteAllLines(out, "run\tstory\tpage\touter\tinner\tsigns\tstay\tnext\tevents\tjobs\tclues\tpeople\tthere\tback\tinnerText\touterText\tinput\tbeat" :: (rows |> List.map (String.concat "\t")))
