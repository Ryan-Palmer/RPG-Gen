// #317: two cures for a move that becomes an attack, on the saved moves and attacks of seen.tsv, and the odds behind #351
// (a skill lost) and #352 (Necrotic slips). The Interpreter's raw answer only; no question is asked after it.
//   fight: the act `Attack` is called `Fight`, in the schema and the prompt.
//   skill: a skill's own name is a kind of act, beside `Check` for raw abilities and saves.
// NEEDS THE GPU, except with --list (the saved pages for the odds) and --dry (builds every request, sends none).
//   dotnet fsi spikes/ready-322/cures.fsx <runs folder> --list | --dry | --run
#load "../refs.fsx"

open System.IO
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]
let mode = fsi.CommandLineArgs[2]
let here = __SOURCE_DIRECTORY__
let http = Cassette.httpClient Cassette.Live

let stories = System.Collections.Concurrent.ConcurrentDictionary<string, (string * int * Page list) list>()

let storiesOf run =
    stories.GetOrAdd(
        run,
        fun run ->
            match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
            | Ok read -> read
            | Error error -> failwith error
    )

type Line =
    { Want: string
      Page: Page
      Seed: int
      Before: Page list
      World: World
      Actor: CharacterId option }

let lineOf want run story number actor =
    let _, seed, all = storiesOf run |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = story)
    let before = all |> List.filter (fun page -> page.Number < number)

    { Want = want
      Page = all |> List.find (fun page -> page.Number = number)
      Seed = seed
      Before = before
      World = Evolve.ofPages before
      Actor = actor }

let fromFile (file: string) =
    [ for line in File.ReadAllLines(Path.Combine(here, file)) do
          let cells = line.Split '\t'
          let actor = if cells.Length > 4 && cells[4] <> "" then Some(CharacterId cells[4]) else None
          fun () -> lineOf cells[0] cells[1] cells[2] (int cells[3]) actor ]

// ---------- the pages for the odds ----------

if mode = "--list" then
    let found =
        [ for folder in Directory.GetDirectories runs |> Array.sort do
              let run = Path.GetFileName folder |> string
              let file = Path.Combine(folder, "pages.jsonl")

              if File.Exists file then
                  match Images.readSet file with
                  | Error _ -> ()
                  | Ok read ->
                      for name, seed, pages in read do
                          for page in pages |> List.filter _.Round.IsNone do
                              for action in page.Interpreted |> Option.map _.Answer |> Option.defaultValue [] do
                                  match action.Kind with
                                  | Check(reason, AbilityCheck _, _, _, _) when
                                      reason.StartsWith("Athletics", System.StringComparison.OrdinalIgnoreCase)
                                      || reason.StartsWith("Acrobatics", System.StringComparison.OrdinalIgnoreCase)
                                      ->
                                      "check", reason, $"{run}\t{name}/{seed}\t{page.Number}\t{Id.character action.Actor}"
                                  | _ -> ()

                              for op in page.Requested do
                                  match op with
                                  | Damage(_, reason, _, Necrotic) -> "harm", reason, $"{run}\t{name}/{seed}\t{page.Number}\t"
                                  | _ -> () ]
        |> List.distinctBy (fun (kind, reason, _) -> kind, reason)

    for kind, reason, line in found do
        printfn "%s\t%s\t%s" kind line reason

// ---------- the two cures ----------

let clone (node: JsonNode) = node.DeepClone()

let child (name: string) (node: JsonNode) =
    match node[name] with
    | null -> failwith $"no {name}"
    | found -> found

let kinds (schema: JsonNode) =
    (schema |> child "properties" |> child "Actions" |> child "items" |> child "properties" |> child "Kind" |> child "anyOf").AsArray()

let replaced (was: string) (now: string) (text: string) =
    if text.Contains was then text.Replace(was, now) else failwith $"not in the text: {was}"

let fight (schema: string) (system: string) =
    replaced "\"Attack\"" "\"Fight\"" schema,
    system |> replaced "- Attack: a blow" "- Fight: a blow" |> replaced "a Contest or an Attack)" "a Contest or a Fight)"

let skillNamed (schema: string) (system: string) =
    match JsonNode.Parse schema with
    | null -> failwith "no schema"
    | root ->
        let all = kinds root
        let check = all[0] |> Option.ofObj |> Option.get |> child "properties" |> child "Check" |> child "properties"
        let kindsOfCheck = (check |> child "check" |> child "anyOf").AsArray()

        let skills =
            (kindsOfCheck[0] |> Option.ofObj |> Option.get
             |> child "properties" |> child "SkillCheck" |> child "properties" |> child "skill" |> child "enum").AsArray()
            |> Seq.map string
            |> Seq.toList

        kindsOfCheck.RemoveAt 0

        for index, skill in List.indexed skills do
            let fields = JsonObject()
            for name in [ "reason"; "difficulty"; "advantage" ] do
                fields[name] <- clone (child name check)

            let inner = JsonObject()
            inner["type"] <- JsonValue.Create "object"
            inner["properties"] <- fields
            inner["required"] <- JsonArray("reason", "difficulty", "advantage")
            inner["additionalProperties"] <- JsonValue.Create false
            let properties = JsonObject()
            properties[skill] <- inner
            let kind = JsonObject()
            kind["type"] <- JsonValue.Create "object"
            kind["properties"] <- properties
            kind["required"] <- JsonArray(JsonValue.Create skill)
            kind["additionalProperties"] <- JsonValue.Create false
            all.Insert(index, kind)

        root.ToJsonString(),
        system
        |> replaced
            "- Check: give the reason first, then the skill (SkillCheck),\n  a raw ability (AbilityCheck) or a saving throw against a danger (SavingThrow), then the difficulty:"
            "- A skill's own name (Athletics, Acrobatics, Stealth and the rest): something that skill covers and that could\n  fail. Give the reason first, then the difficulty.\n- Check: a raw ability (AbilityCheck) or a saving throw against a danger (SavingThrow). The reason first. Difficulty:"

let system = Prompts.interpreter.Replace("\r\n", "\n")

let interpretation (cure: string -> string -> string * string) (line: Line) =
    let view = Interpret.view line.World line.Before
    let schema, user = Interpret.interpretRequest line.World view line.Page.Input
    let schema, system = cure schema system
    system, user, "Interpretation", schema, 800

let resolution (line: Line) =
    let mechanics = Mechanics.run (Rng.forPageMixed (uint64 line.Seed) line.Page.Number) line.World line.Page.Actions

    let user =
        Prompts.resolveUser
            (Slice.resolversState mechanics.World line.Before)
            line.Page.Input
            line.Page.Actions
            (Slice.rolls mechanics.World line.Page.Rolls)
            (Slice.facts line.World mechanics.World mechanics.Events)
        + Prompts.questNote mechanics.World

    Prompts.resolver, user, "Resolution", Schema.forType<Resolution>(Schema.Ids.ofWorld mechanics.World), 3000

let ask (system, user, name, schema, cap) =
    if mode = "--dry" then
        JsonNode.Parse(schema: string) |> ignore
        Error $"dry: {String.length user} characters"
    else
        (Llm.jsonWithLogprobs http Llm.defaults system user name schema cap CancellationToken.None).Result |> fst

/// The odds at the first token with a letter after each `name`, and at the token after it.
let odds (name: string) (tokens: (string * Map<string, float>) list) =
    for index in tokens |> List.indexed |> List.filter (fun (_, (token, _)) -> token.Trim('"') = name) |> List.map fst do
        for token, tops in tokens
                           |> List.skip (index + 1)
                           |> List.skipWhile (fun (token, _) -> token |> Seq.forall (System.Char.IsLetter >> not))
                           |> List.truncate 2 do
            let shown = tops |> Map.toList |> List.sortByDescending snd |> List.truncate 6 |> List.map (fun (word, odds) -> $"{word} {odds:F2}") |> String.concat ", "
            printfn "    %-10s %s" token shown

/// The kind the actor's acts were given: the case names, with the kind of check inside.
let kindOf (actor: CharacterId option) (text: string) =
    [ match JsonNode.Parse text with
      | null -> ()
      | root ->
          for action in (child "Actions" root).AsArray() do
              match action with
              | null -> ()
              | action when actor |> Option.forall (fun actor -> string (child "Actor" action) = Id.character actor) ->
                  let kind = Seq.head ((child "Kind" action).AsObject())
                  let inner = kind.Value |> Option.ofObj |> Option.bind (fun value -> value["check"] |> Option.ofObj)
                  kind.Key, (match inner with Some check when kind.Key = "Check" -> (Seq.head (check.AsObject())).Key | _ -> "")
              | _ -> () ]

if mode <> "--list" then
    if mode = "--run" then
        (ModelGuard.detect "before the probe").Result |> ignore

    let plain schema system = schema, system

    for line in fromFile "odds.tsv" do
        let line = line ()
        let request = if line.Want = "check" then interpretation plain line else resolution line

        match ask request with
        | Error error -> printfn "%s p%d %s" line.Want line.Page.Number error
        | Ok reply ->
            printfn "%s | p%d | %s" line.Want line.Page.Number line.Page.Input
            odds (if line.Want = "check" then "check" else "damageType") reply.Tokens

    let seen = fromFile "seen.tsv" |> List.map (fun line -> line ())
    let moves = seen |> List.filter (fun line -> line.Want = "move")
    let attacks = seen |> List.filter (fun line -> line.Want = "attack") |> List.indexed |> List.filter (fun (index, _) -> index % 2 = 0) |> List.map snd

    for want, lines in [ "move", moves; "attack", attacks ] do
        for name, cure in [ "fight", fight; "skill", skillNamed ] do
            let answers =
                [ for line in lines do
                      match ask (interpretation cure line) with
                      | Error error ->
                          printfn "%s %s p%d %s" name want line.Page.Number error
                          "error"
                      | Ok reply ->
                          let kind =
                              kindOf line.Actor reply.Text
                              |> List.map (fun (kind, check) -> if check = "" then kind else $"{kind}/{check}")
                              |> String.concat " + "

                          printfn "%s %s p%d | %s | %s" name want line.Page.Number line.Page.Input kind
                          if kind = "" then "no act" else kind ]

            printfn "TOTAL %s %s (%d): %A" name want lines.Length (answers |> List.countBy id |> List.sortByDescending snd)
