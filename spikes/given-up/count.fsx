// Where the player's own words have a hero give up a thing of their own, and whether the log follows (docs/design/given-up.md). No model.
//   dotnet fsi spikes/given-up/count.fsx <evals/runs> <first run> <file with paths of other pages.jsonl> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let runs, first, others, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]

let worlds story (pages: Page list) =
    let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
    let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed whole do
          if index > 0 then
              { Run = "hand"; Story = story; Page = page; Earlier = List.take index whole; Before = worlds[index]; After = worlds[index + 1] } ]

let byHand =
    File.ReadAllLines others
    |> Seq.collect (fun path ->
        try
            let folder = DirectoryInfo(Path.GetDirectoryName path)
            match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
            | Ok story -> worlds folder.Name story.Pages
            | Error _ -> []
        with _ -> [])
    |> List.ofSeq

let pages =
    Seq.append
        byHand
        (stories runs
         |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet"))
         |> Seq.collect (fun story -> try turns story with _ -> []))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq

let options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
let quoted = Regex("[“\"][^”\"]*[”\"]")
let sentences (input: string) = Regex.Split(quoted.Replace(input, "_"), @"(?<=[.!?;])\s+|\n+") |> List.ofArray |> List.filter (fun one -> not (one.TrimEnd().EndsWith '?'))

/// Every verb by which a thing may leave a hero: the wide net, to be read.
let gives =
    @"(?:throws?|threw|hurls?|toss(?:es)?|flings?|drops?|leaves?|abandons?|discards?|puts?|sets?|lays?|places?|burns?|buries|bury|sinks?|casts?|heaves?|chucks?|kicks?|lets?\s+go|smash(?:es)?|tears?|rips?|ties|tie|knots?|fastens?|loops?|lashes|lash|wedges?|jams?|plants?|sticks?|hangs?|hooks?|props?|slides?|rolls?|pours?|empt(?:y|ies)|stuffs?|hides?|stows?|lowers?|pins?|nails?|spikes?|spreads?|lights?|feeds?|sacrifices?|offers?)"

let names (item: Item) = Cues.namingWords (Cues.ownName item) |> List.map (fun word -> Regex.Escape word) |> String.concat "|"

/// The verb and, at most five words on, the thing.
let wide (item: Item) =
    match names item with
    | "" -> None
    | names -> Some(Regex($@"\b{gives}\s+(?:[\w'’-]+\s+){{0,5}}?(?:{names})\b", options))

/// The narrow reading, as `Packs.usedUp` is sure: the verb, then the thing itself, said to be the hero's own or the only one that can be meant.
let unsure =
    Regex(@"\b(?:not|never|without|if|unless|tries|try|trying|attempts?|want(?:s|ed)?|would|could|can|cannot|may|might|will|should|asks?|offers?|before|until|about|almost|pretends?|thinks?|or)\b|n['’]t\b", options)

let party (world: World) who = List.contains who world.Party
let live (item: Item) = not (item.Tags.Contains "destroyed" || item.Tags.Contains "hidden")
let head (item: Item) = Cues.namingWords (Cues.ownName item) |> List.tryLast

type Fate = Lies | Gone

let fate (item: Item) (sentence: string) : (Fate * string) option =
    match head item with
    | None -> None
    | Some noun ->
        let noun = Regex.Escape(Regex.Replace(noun, "s$", "")) + "s?"
        let own = $@"(?:his|her|their|my|our|the)\s+(?:(?!(?:of|and|from|with|at|to|in|on|for)\b)[\w-]+\s+){{0,2}}(?:{noun})\b"
        let water = @"(?:over\s?board|away|(?:in|into|down)\s+(?:the\s+)?(?:\w+\s+){0,2}(?:sea|water|river|canal|fire|flames|well|lake|harbou?r|surf|waves|tide|abyss|pit|chasm|swamp|bog|shaft|hearth)|(?:off|over)\s+the\s+(?:\w+\s+){0,2}(?:cliff|ridge|edge|side|rail|bridge|parapet))"
        let place = @"(?:here|there|behind|(?:on|under|beneath|by|beside|against|near|next\s+to|at|to|around|round|between|among|across|in|inside|into)\s+(?:the|a|an|one)\s+)"
        let one verbs rest = Regex.Match(sentence, $@"\b(?:{verbs})\s+(?:down\s+)?{own}\s+{rest}", options)
        let plain verbs = Regex.Match(sentence, $@"\b(?:{verbs})\s+{own}(?=\s*(?:[.,;!]|and\b|then\b|$))", options)
        let tried fate (found: Match) = if found.Success && not (unsure.IsMatch sentence[.. found.Index]) then Some(fate, found.Value) else None

        [ one "throws?|hurls?|toss(?:es)?|flings?|heaves?|chucks?|casts?|drops?|kicks?" water |> tried Gone
          plain "burns?|abandons?|discards?|smash(?:es)?|drops?|throws? away|throws? down|puts? down|sets? down|lays? down|leaves? behind" |> tried Lies
          one "leaves?|drops?|ties|tie|fastens?|knots?|lashes|lash|loops?|wedges?|jams?|plants?|hangs?|props?|hides?|buries|bury|sets?|puts?|lays?|places?" place |> tried Lies
          one "puts?|sets?|lays?" @"(?:down|aside)\b" |> tried Lies ]
        |> List.tryPick id

let rows =
    [ for turn in pages do
          let before, page = turn.Before, turn.Page

          for sentence in sentences page.Input do
              for item in before.Items.Values |> Seq.filter live do
                  match World.keeperOf before item |> Option.filter (party before), wide item with
                  | Some keeper, Some wide when wide.IsMatch sentence ->
                      let now = turn.After.Items.TryFind item.Id
                      let withKeeper = now |> Option.filter live |> Option.bind (World.keeperOf turn.After)

                      let state =
                          match withKeeper with
                          | Some who when who = keeper -> "KEPT"
                          | Some who when party turn.After who -> "to a comrade"
                          | Some _ -> "to somebody else"
                          | None when now |> Option.forall (fun one -> one.Tags.Contains "destroyed") -> "destroyed"
                          | None -> "lies somewhere"

                      // Alike: another thing in the party or in reach that the same word names.
                      let alike =
                          before.Items.Values
                          |> Seq.filter (fun other ->
                              other.Id <> item.Id && live other
                              && (head other |> Option.map _.ToLowerInvariant()) = (head item |> Option.map _.ToLowerInvariant())
                              && (match World.keeperOf before other with
                                  | Some who -> before.Characters.TryFind who |> Option.exists (fun one -> one.Location = before.PartyLocation)
                                  | None -> other.Holder = InLocation before.PartyLocation))
                          |> Seq.length

                      let isStopped =
                          // The keeper's own, as `Packs.usedUp` has it: a comrade's lost roll says nothing of the thing.
                          page.Rolls |> List.exists (function
                              | Checked(who, _, _, _, false)
                              | Refused(who, _)
                              | Skipped(who, _) -> who = keeper
                              | _ -> false)

                      let fight = before.Combat.IsSome || turn.After.Combat.IsSome || page.Round.IsSome
                      let made = Evolve.pageEvents page |> List.exists (function ItemCreated one when Names.thingKey one.Name = Names.thingKey item.Name -> true | _ -> false)
                      state, fight, isStopped, alike, made, fate item sentence, turn, item, keeper, sentence
                  | _ -> () ]

let verdict (state, fight, stopped, alike, _, fate, _, _, _, _) =
    match fate with
    | None -> "words not sure"
    | Some _ when fight -> "in a fight"
    | Some _ when stopped -> "a roll lost or an act refused"
    | Some _ when alike > 0 -> "two could be meant"
    | Some(fate: Fate, _) when state = "KEPT" -> $"WOULD MOVE: {fate}"
    | Some _ -> "the log follows"

let lines =
    [ $"pages {pages.Length}, by hand {byHand.Length}"
      for (state, fight), count in rows |> List.countBy (fun (state, fight, _, _, _, _, _, _, _, _) -> state, fight) |> List.sort do
          $"{count, 5}  wide: {state}" + (if fight then " (fight)" else "")
      for verdict, count in rows |> List.countBy verdict |> List.sort do
          $"{count, 5}  narrow: {verdict}"
      for row in rows |> List.sortBy (fun row -> verdict row) do
          let state, fight, stopped, alike, made, fate, turn, item, keeper, sentence = row
          if state = "KEPT" || fate.IsSome then
              $"== {verdict row} | {state} fight={fight} stopped={stopped} alike={alike} made={made} | {turn.Run} {turn.Story} p{turn.Page.Number} | {item.Name} ({keeper}) {item.Kind.IsWeapon}"
              $"   SAID {sentence}"
              $"   ACTS {turn.Page.Actions |> List.map _.Intent}"
              $"   BEAT {turn.Page.Beat}" ]

File.WriteAllLines(report, lines)
lines |> List.filter (fun line -> not (line.StartsWith "==" || line.StartsWith "   S" || line.StartsWith "   A" || line.StartsWith "   B")) |> List.iter (printfn "%s")
