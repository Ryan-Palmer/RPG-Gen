// Whoever follows a sign finds something (#383, docs/design/signs-followed.md), step 1: the questions alone.
//   dotnet fsi followed.fsx cases <runs> <questions.tsv> <out folder>   no model: packet-follow.md for the readers, cases.jsonl for the questions
//   dotnet fsi followed.fsx tune <runs> <out.tsv> <first tuning.tsv>    Gemma: the spent acts of heard-threats and the 74 signs of looks.tsv
//   dotnet fsi followed.fsx ask <cases.jsonl> <out.tsv> [<ids to ask three times>]   Gemma: the unseen pages
//   dotnet fsi followed.fsx show                                        no model: prints the three questions
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

// ---------- Question 1: does this hero go after it? As heard-threats.md froze it (e2bce2c6). ----------

let goWords = [ "GO"; "OTHER" ]

let goRule =
    "You help run a D&D storybook game. A page sometimes lets the heroes hear, feel or glimpse somebody or something without showing what it is. You read what one hero does next and say whether that hero goes to find out what it is."

/// Somebody who might be meant already, or a new cause: its code in cause-reader.md, or a name.
type Cause = { Key: string; Text: string; Meant: bool }

type Case =
    { Id: string
      Pages: string // the last two pages, as the player read them
      Here: string
      Input: string
      Actor: string
      Act: string
      Causes: Cause list }

let private page (case: Case) =
    [ $"The last pages:\n{case.Pages}\n"
      $"Known to be here: {case.Here}"
      $"The player now writes: {case.Input}"
      $"{case.Actor}'s part: {case.Act}" ]

let goQuestion (case: Case) (order: string list) =
    let meaning =
        Map
            [ "GO",
              $"these pages let the heroes hear, feel or glimpse somebody or something and have not yet shown or explained it, and {case.Actor} goes after it: moves towards it, looks or peers for it, lights up the dark to see it, listens for it, calls to it or strikes at it"
              "OTHER",
              $"anything else: nothing here is still unknown, or {case.Actor} only guards, hides, waits or gets a weapon ready, or acts on somebody or something the pages plainly show or that is listed here, or goes for something that only the player speaks of" ]

    String.Join(
        "\n",
        page case
        @ [ $"What does {case.Actor} do?" ]
        @ QuestionPrompts.optionLines meaning order
        @ [ QuestionPrompts.oneWord order ]
    )

// ---------- Lettered questions ----------

let lettered (text: string list) ask (options: string list) =
    let letters = Creatures.letters options.Length
    let lines = List.map2 (fun letter option -> $"{letter}: {option}") letters options
    let choices = String.concat ", " letters
    String.Join("\n", text @ [ ask ] @ lines @ [ $"Answer with one letter: {choices}." ])

// ---------- Question 1b, only on a sure GO: now, or only getting ready? ----------

let nowRule =
    "You help run a D&D storybook game. The heroes know that somebody or something unseen is near. You read what one hero does next and say whether that hero tries to find it now, or only gets ready for it."

let now, ready = "now", "ready"

let nowQuestion (case: Case) (order: string list) =
    let text option =
        if option = now then
            $"{case.Actor} tries to find it now: goes or runs to where it is, searches or peers for it, stops to listen for it, calls out to it, or chases it"
        else
            $"{case.Actor} only gets ready for it: draws or raises a weapon, lights a torch or lamp, takes up a guard, hides, waits for it to come, or warns the others"

    lettered (page case) $"What does {case.Actor} do about it?" (order |> List.map text)

// ---------- Question 2: who fits what was heard or glimpsed? ----------

let whoRule =
    "You help run a D&D storybook game. The last pages let the heroes hear, feel or glimpse somebody or something that was not shown. They now find out who or what it is. You say who it can be, so that every sound, shape and trace that the pages told of is explained and nothing they told has to be taken back."

let people =
    [ "P1", "somebody at work here who has not noticed the heroes"
      "P2", "somebody who hides here, a child perhaps"
      "P3", "somebody hurt, stuck or lost"
      "P5", "somebody who is as afraid of the heroes as they are of them"
      "P6", "a thief who is making off" ]

/// Each with its stat block.
let foes =
    [ "F1", "wolf", "a wolf"
      "F2", "bandit", "a robber lying in wait"
      "F3", "giant-rat", "a giant rat"
      "F4", "giant-crab", "a giant crab"
      "F5", "giant-octopus", "a giant octopus: long arms in dark water"
      "F6", "crocodile", "a crocodile"
      "F7", "giant-venomous-snake", "a giant snake"
      "F8", "giant-spider", "a giant spider"
      "F9", "skeleton", "a walking skeleton: bare bones"
      "F10", "zombie", "a walking corpse: slow and heavy, rotting or drowned"
      "F11", "ghoul", "a ghoul: a lean, quick, pale eater of the dead"
      "F12", "shadow", "a living shadow: darkness that moves, with no body"
      "F13", "gray-ooze", "a grey ooze: wet living slime"
      "F14", "goblin-warrior", "a goblin"
      "F15", "kobold-warrior", "a kobold: small, scaly, on two legs"
      "F16", "merfolk-skirmisher", "one of the merfolk"
      "F17", "harpy", "a harpy" ]

let whoQuestion (pages: string) (input: string) (order: Cause option list) =
    lettered
        ([ $"The last pages:\n{pages}\n" ] @ (if input = "" then [] else [ $"The player now writes: {input}" ]))
        "Who or what fits what the heroes heard, felt or glimpsed and have not seen plainly?"
        (order |> List.map (Option.map _.Text >> Option.defaultValue "none of these fits, or nothing here is still unknown"))

// One cause at a time.
let fitWords = [ "YES"; "NO" ]

let fitRule =
    "You help run a D&D storybook game. The last pages let the heroes hear, feel or glimpse somebody or something that was not shown. You judge one answer to who or what it was. Be strict: a pale hand is no crab's, and a light tread is no walking corpse's."

let fitQuestion (pages: string) (cause: Cause) =
    String.Join(
        "\n",
        [ $"The last pages:\n{pages}\n"
          "Think of what the heroes heard, felt or glimpsed here and have not seen plainly: its sound, its size and shape, how it moves, and the place."
          $"Could it have been this: {cause.Text}?"
          "YES: this explains all that the pages told of it, and nothing they told has to be taken back."
          "NO: something that they told does not fit this."
          "Answer with one word: YES, NO." ]
    )

let causes (earlier: Page list) (world: World) =
    let told = earlier |> List.map _.Narration |> String.concat " "
    let isUnmet (person: Character) = person.Life <> Dead && not (List.contains person.Id world.Party) && not (told.Contains(person.Name, StringComparison.OrdinalIgnoreCase))
    let here = World.present world |> List.filter isUnmet |> List.map (fun person -> { Key = person.Name; Text = $"{person.Name}, who is here: {clean person.Visual}"; Meant = true })

    let ofEvents =
        match world.Arc with
        | None -> []
        | Some arc ->
            StoryArc.atParty world
            |> List.collect _.Needs
            |> List.distinct
            |> List.choose (fun key -> arc.Cast |> List.tryFind (fun entry -> entry.Key = key))
            |> List.filter (fun entry -> (entry.Kind = CastPerson || entry.Kind = CastCreature) && not (here |> List.exists (fun one -> one.Key = entry.Name)))
            |> List.filter (fun entry -> not (told.Contains(entry.Name, StringComparison.OrdinalIgnoreCase)))
            |> List.map (fun entry -> { Key = entry.Name; Text = $"{entry.Name}: {clean entry.Role}"; Meant = true })

    let isFair key = Dangers.suits world (Some key) && (Srd.tryStatBlock key |> Option.exists (fun block -> block.Xp <= Dangers.limit world))

    here @ ofEvents
    @ [ for key, text in people -> { Key = key; Text = text; Meant = false } ]
    @ [ for key, block, text in foes do if isFair block then { Key = key; Text = text; Meant = false } ]

// ---------- The pages ----------

let dice (world: World) (page: Page) =
    page.Rolls
    |> List.choose (function
        | Checked(who, what, _, _, won) when List.contains who world.Party -> Some(who, $"{what} " + (if won then "won" else "lost"))
        | Contested(who, _, _, _, won) when List.contains who world.Party -> Some(who, "a contest " + (if won then "won" else "lost"))
        | Unrolled who when List.contains who world.Party -> Some(who, "no roll needed")
        | Refused(who, _) when List.contains who world.Party -> Some(who, "could not be done")
        | _ -> None)
    |> List.map (fun (who, what) -> $"{world.Characters[who].Name}: {what}")
    |> String.concat "; "

/// The acts of a page that came out: a roll won, none needed, or a blow at nobody.
let acts (turn: Saved.Turn) =
    let cameOut (action: PlannedAction) =
        turn.Page.Rolls
        |> List.exists (function
            | Checked(actor, _, _, _, won)
            | Contested(actor, _, _, _, won) -> won && actor = action.Actor
            | Unrolled actor -> actor = action.Actor
            | Refused(actor, why) -> actor = action.Actor && why.Contains "nobody here is its target"
            | _ -> false)

    turn.Page.Actions |> List.filter (fun action -> List.contains action.Actor turn.Before.Party && cameOut action)

let here (world: World) =
    let people =
        World.present world
        |> List.filter (fun person -> not (List.contains person.Id world.Party) && not (person.Tags.Contains "hidden"))
        |> List.map (fun person -> if person.Life = Dead then $"{person.Name} (dead)" else person.Name)

    if people.IsEmpty then "nobody but the heroes" else String.concat ", " people

let lastTwo (pages: Page list) = pages |> List.rev |> List.truncate 2 |> List.rev |> List.map (_.Narration >> clean) |> String.concat "\n"

let caseOf id (turn: Saved.Turn) (action: PlannedAction) =
    { Id = id
      Pages = lastTwo turn.Earlier
      Here = here turn.Before
      Input = clean turn.Page.Input
      Actor = turn.Before.Characters[action.Actor].Name
      Act = clean action.Intent
      Causes = causes turn.Earlier turn.Before }

let storyOf (runs: string) (run: string) name =
    RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run))
    |> Result.defaultWith failwith
    |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = name)

// ---------- Asking ----------

let engine = lazy (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)
let private asked = ref 0
let private odds rule (question: string) words =
    asked.Value <- asked.Value + 1
    fst (Shared.askOdds engine.Value "followcheck" rule question words CancellationToken.None).Result

let sure = 0.8

/// The least odds of GO over the two orders.
let goShare (case: Case) =
    [ goWords; List.rev goWords ]
    |> List.map (fun order -> odds goRule (goQuestion case order) goWords)
    |> Odds.sharesInEveryOrder goWords
    |> Option.map (List.map (fun share -> share "GO") >> List.min)
    |> Option.defaultValue 0.0

/// The odds of "now" in each order.
let nowShares (case: Case) =
    let letters = Creatures.letters 2

    [ [ now; ready ]; [ ready; now ] ]
    |> List.map (fun order ->
        odds nowRule (nowQuestion case order) letters
        |> Option.bind (fun found -> Creatures.shares [ (order, Some found) ])
        |> Option.map (List.find (fst >> (=) now) >> snd)
        |> Option.defaultValue 0.0)

/// What it turns out to be: the cause that fits best, if any has a share at all (0.02). Frozen after two tunings: dice among
/// several good ones were accepted less often (67 to 73% against 77%). One of those who might be meant already
/// (`Meant`) in front: nobody is made.
/// Each cause asked about alone: the odds that it fits. A list to pick from gave "a walking corpse" on 48 of 74 signs.
let fitShares (pages: string) (listed: Cause list) =
    [ for cause in listed ->
          let share = odds fitRule (fitQuestion pages cause) fitWords |> Option.bind (fun found -> Odds.sharesInEveryOrder fitWords [ Some found ])
          Some cause, share |> Option.map (fun shares -> shares.Head "YES") |> Option.defaultValue 0.0 ]
    |> List.sortByDescending snd

let whoShares (pages: string) input (listed: Cause list) =
    let options = (listed |> List.map Some) @ [ None ]
    let letters = Creatures.letters options.Length

    [ options; List.rev options ]
    |> List.map (fun order -> order, odds whoRule (whoQuestion pages input order) letters)
    |> Creatures.shares
    |> Option.defaultValue []
    |> List.sortByDescending snd

let private told (shares: (Cause option * float) list) =
    shares
    |> List.filter (fun (_, share) -> share >= 0.02)
    |> List.map (fun (cause, share) ->
        let key = cause |> Option.map (fun cause -> (if cause.Meant then "*" else "") + cause.Key) |> Option.defaultValue "NONE"
        $"{key}={share:F2}")
    |> String.concat ","

let private cell (share: float) = share.ToString "F2"
let args = fsi.CommandLineArgs

match args[1] with
| "show" ->
    let case = { Id = "x"; Pages = "(two pages)"; Here = "nobody but the heroes"; Input = "(the player's words)"; Actor = "Tamsin"; Act = "(their part)"; Causes = [ for key, text in people -> { Key = key; Text = text; Meant = false } ] }
    printfn $"{goRule}\n\n{goQuestion case goWords}\n\n----\n{nowRule}\n\n{nowQuestion case [ now; ready ]}\n\n----\n{whoRule}\n\n{whoQuestion case.Pages case.Input ((case.Causes |> List.map Some) @ [ None ])}"
| "cases" ->
    let found =
        [ for index, line in File.ReadAllLines args[3] |> Array.indexed do
              let row = line.Split '\t'
              let from = int row[3]
              let turns = Saved.turns (row[0], storyOf args[2] row[0] $"{row[1]}/{row[2]}") |> List.filter (fun turn -> turn.Page.Number >= from && turn.Page.Number < from + 8)
              let name = $"S{index + 1:D2}"
              let before = turns.Head.Earlier |> List.rev |> List.truncate 2 |> List.rev

              let packet =
                  [ $"## {name}"
                    for page in before do
                        "(before)"
                        $"  THE PAGE: {clean page.Narration}"
                    for turn in turns do
                        $"[{name}-p{turn.Page.Number}]"
                        $"  THE PLAYER: {clean turn.Page.Input}"
                        $"  DICE: {dice turn.Before turn.Page}"
                        $"  THE PAGE: {clean turn.Page.Narration}"
                    "" ]

              packet, [ for turn in turns do yield! acts turn |> List.map (caseOf $"{name}-p{turn.Page.Number}" turn) ] ]

    for index, part in found |> List.map fst |> List.splitInto 2 |> List.indexed do
        File.WriteAllLines(Path.Combine(args[4], $"packet-follow-{index + 1}.md"), List.concat part)

    let cases = found |> List.collect snd
    File.WriteAllLines(Path.Combine(args[4], "cases.jsonl"), cases |> List.map Json.serialize)
    printfn $"{found.Length} stretches, {cases.Length} acts on {(cases |> List.distinctBy _.Id).Length} pages"
| "tune" ->
    let clock = Diagnostics.Stopwatch.StartNew()
    let old = Path.Combine(__SOURCE_DIRECTORY__, "../heard-threats-383")
    // The acts that question 1 let through in the first tuning, and two in five of the signs.
    let chosen = File.ReadAllLines args[4] |> Array.map (fun line -> line.Split '\t') |> Array.filter (fun row -> row[0] = "act" && float row[3] >= sure) |> Array.map (fun row -> row[1]) |> Set.ofArray
    let acts =
        [ for file in [ "tune.jsonl"; "blind.jsonl" ] do
              for line in File.ReadAllLines(Path.Combine(old, file)) do
                  let case = Text.Json.Nodes.JsonNode.Parse(line).AsObject()
                  let text (name: string) = case[name].GetValue<string>()
                  if chosen.Contains(text "Id") then
                      text "Label", { Id = text "Id"; Pages = text "Pages"; Here = text "Here"; Input = text "Input"; Actor = text "Actor"; Act = text "Act"; Causes = [] } ]

    use out = new StreamWriter(args[3])
    for label, case in acts do
        out.WriteLine(String.Join("\t", "act", case.Id, label, "-", nowShares case |> List.map cell |> String.concat ","))

    let signs = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "causes.tsv")) |> Array.skip 1 |> Array.map (fun line -> line.Split('\t')[0]) |> Array.indexed |> Array.filter (fun (index, _) -> index % 5 < 2) |> Array.map snd |> Set.ofArray
    for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "looks.tsv")) |> Array.skip 1 do
        let row = line.Split '\t'
        if signs.Contains row[0] then
            let turn = Saved.turns (row[1], storyOf args[2] row[1] row[2]) |> List.find (fun turn -> turn.Page.Number = int row[3])
            let pages = turn.Earlier @ [ turn.Page ]
            out.WriteLine(String.Join("\t", "sign", row[0], "", told (fitShares (lastTwo pages) (causes pages turn.After))))
    printfn $"{asked.Value} calls took {clock.Elapsed.TotalSeconds:F0} s"
| "ask" ->
    let clock = Diagnostics.Stopwatch.StartNew()
    let thrice = args |> Array.tryItem 4 |> Option.map (File.ReadAllLines >> Set.ofArray) |> Option.defaultValue Set.empty
    let cases = File.ReadAllLines args[2] |> Array.map (Json.deserialize<Case> >> Result.defaultWith failwith)
    use out = new StreamWriter(args[3])

    for case in cases do
        for repeat in 1 .. (if thrice.Contains case.Id then 3 else 1) do
            let go = goShare case
            let isNow = if go >= sure then List.max (nowShares case) else 0.0
            let who = if isNow > 1.0 - sure && repeat = 1 then told (fitShares case.Pages case.Causes) else ""
            out.WriteLine(String.Join("\t", case.Id, case.Actor, repeat, cell go, cell isNow, who))
    printfn $"{asked.Value} calls took {clock.Elapsed.TotalSeconds:F0} s"
| other -> failwith $"unknown: {other}"
