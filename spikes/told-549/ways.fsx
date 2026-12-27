// #550: does a page that names the place tell code's way? Prints the saved pages where no sentence that names the place (nor the one before it) has a word of a sign. No model.
//   dotnet fsi spikes/told-549/ways.fsx
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
let signs = set [ "track"; "tracks"; "trail"; "scuff"; "scuffs"; "drag"; "mark"; "marks"; "print"; "prints"; "footprint"; "footprints"; "sound"; "sounds"; "noise"; "noises"; "movement"; "footstep"; "footsteps"; "cloth"; "scrap"; "light"; "lights"; "commotion" ]
let sentences (text: string) = Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?][""”']?)\s+") |> List.ofArray
let hasSign (place: CastEntry) (text: string) =
    let bare = text.Replace((if place.Name.StartsWith "The " then place.Name.Substring 4 else place.Name), "", StringComparison.OrdinalIgnoreCase)
    Text.RegularExpressions.Regex.Matches(bare.ToLowerInvariant(), "[a-z]+") |> Seq.exists (fun word -> signs.Contains word.Value)
let toward (text: string) = Text.RegularExpressions.Regex.IsMatch(text, @"\b(toward|towards|direction|back|led|leads|leading|way|path|from)\b", Text.RegularExpressions.RegexOptions.IgnoreCase)
let rows =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261227" && Path.GetFileName folder < "20261227-2159") |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect (fun (run, story) -> Saved.turns (run, story))
    |> Seq.collect (fun turn ->
        [ for event in turn.Page.Events do
              match event, turn.After.Arc with
              | WayFound(key, words, _), Some arc ->
                  match arc.Beats |> List.find (fun beat -> beat.Key = key) |> StoryArc.placeNeed arc.Cast with
                  | Some place -> turn, words, place
                  | None -> ()
              | _ -> () ])
    |> List.ofSeq
let naming place (text: string) = "" :: sentences text |> List.pairwise |> List.filter (snd >> StoryArc.namesPlace place)
let distinct = rows |> List.distinctBy (fun (turn, words, _) -> words, turn.Page.Narration)
printfn "%d ways, %d different pages" rows.Length distinct.Length
let same = distinct |> List.filter (fun (turn, _, place) -> naming place turn.Page.Narration |> List.exists (snd >> hasSign place))
let near = distinct |> List.filter (fun (turn, _, place) -> naming place turn.Page.Narration |> List.exists (fun (before, own) -> hasSign place own || hasSign place before))
printfn "a sign in the naming sentence %d, or the one before %d" same.Length near.Length
for turn, words, place in distinct do
    if not (naming place turn.Page.Narration |> List.exists (snd >> hasSign place)) then
        printfn "\n## %s %s p%d %s\nWORDS %s\nLINE %s" turn.Run turn.Story turn.Page.Number place.Name words turn.Page.Input
        for before, own in naming place turn.Page.Narration do printfn "  > [%s] %s" before own

// How often would a page that code told no way on pass the same test? Pages of the same runs that name the place of an event that waits elsewhere.
let plain =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261225" && Path.GetFileName folder < "20261227-2159") |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect (fun (run, story) -> Saved.turns (run, story))
    |> Seq.filter (fun turn -> (WayClue.told turn.Page.Events).IsNone && not (turn.Page.Events |> List.exists _.IsPartyMoved))
    |> Seq.collect (fun turn ->
        match turn.Before.Arc with
        | Some arc ->
            arc.Beats
            |> List.filter (fun beat -> StoryArc.placeOf arc beat <> Some turn.After.PartyLocation)
            |> List.choose (StoryArc.placeNeed arc.Cast) |> List.distinctBy _.Key
            |> List.filter (fun place -> StoryArc.namesPlace place turn.Page.Narration)
            |> List.map (fun place -> turn, place)
        | None -> [])
    |> Seq.distinctBy (fun (turn, place) -> turn.Page.Narration, place.Name)
    |> List.ofSeq
let pass test = plain |> List.filter (fun (turn, place) -> naming place turn.Page.Narration |> List.exists (test place)) |> List.length
printfn "\nno way told, the place named: %d; a sign in the sentence %d; or the one before %d; in the sentence with a direction word %d"
    plain.Length (pass (fun place (_, own) -> hasSign place own)) (pass (fun place (before, own) -> hasSign place own || hasSign place before)) (pass (fun place (_, own) -> hasSign place own && toward own))
printfn "told ways with a direction word too: %d of %d" (distinct |> List.filter (fun (turn, _, place) -> naming place turn.Page.Narration |> List.exists (fun (before, own) -> (hasSign place own || hasSign place before) && toward own)) |> List.length) distinct.Length
let found test = distinct |> List.filter (fun (turn, _, place) -> naming place turn.Page.Narration |> List.exists (test place)) |> List.length
for name, test in
    [ "A: sign and direction in the naming sentence", (fun place (_, own) -> hasSign place own && toward own)
      "B: direction there, sign there or in the one before", (fun place (before, own) -> (hasSign place own || hasSign place before) && toward own) ] do
    printfn "%s: told ways %d of %d, pages told none %d of %d" name (found test) distinct.Length (pass test) plain.Length
let private along (text: string) = toward text || Text.RegularExpressions.Regex.IsMatch(text, @"\bat\b", Text.RegularExpressions.RegexOptions.IgnoreCase)
let strict place (_, own) = hasSign place own && along own
printfn "A with 'at': told ways %d of %d, pages told none %d of %d" (found strict) distinct.Length (pass strict) plain.Length
let tells place (before, own) = WayClue.tells place $"{before} {own}"
printfn "As built (WayClue.tells): told ways %d of %d, pages told none %d of %d" (found tells) distinct.Length (pass tells) plain.Length
for turn, words, place in distinct do
    if not (WayClue.tells place turn.Page.Narration) then
        printfn "a second telling: %s p%d %s" turn.Run turn.Page.Number words
        for before, own in naming place turn.Page.Narration do printfn "    > [%s] %s" before own
