// #351: the Interpreter's raw answer on the lines of seen.tsv or blind.tsv, each in its own story as it stood (or on its
// fixture), asked as head asks it and as this build asks it, turn about. Head's request is this build's with the plain
// check's old name put back in the schema and the prompt, which is all that changed (`git diff v2 -- src`).
// NEEDS THE GPU, except with --dry (builds every request, sends none). After `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/skill-351/replay.fsx <runs folder> seen|blind [--repeats N] [--dry]
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.toList
let runs, setName = arguments[1], arguments[2]
let dry = arguments |> List.contains "--dry"
let repeats = arguments |> List.tryFindIndex ((=) "--repeats") |> Option.map (fun index -> int arguments[index + 1]) |> Option.defaultValue 1
let http = Cassette.httpClient Cassette.Live

type Line =
    { Label: string
      Where: string
      Actor: string
      Input: string
      World: World
      Pages: Page list }

let stories = System.Collections.Concurrent.ConcurrentDictionary<string, (string * int * Page list) list>()

let storiesOf run =
    stories.GetOrAdd(
        run,
        fun run ->
            match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
            | Ok read -> read
            | Error error -> failwith error
    )

let lineOf (text: string) =
    match text.Split '\t' with
    | [| label; "fixture"; fixture; _; actor; input |] ->
        { Label = label; Where = fixture; Actor = actor; Input = input; World = Fixtures.world fixture; Pages = Fixtures.pages fixture }
    | [| label; run; story; number; actor; _ |] ->
        let _, _, all = storiesOf run |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = story)
        let before = all |> List.filter (fun page -> page.Number < int number)
        let input = (all |> List.find (fun page -> page.Number = int number)).Input
        { Label = label; Where = $"{story} p{number}"; Actor = actor; Input = input; World = Evolve.ofPages before; Pages = before }
    | cells -> failwith $"{cells.Length} cells: {text}"

/// What the hero's acts were written as, and the reason of a check.
let written (actor: string) (actions: PlannedAction list) =
    actions
    |> List.filter (fun action -> Id.character action.Actor = actor)
    |> List.map (fun action ->
        match action.Kind with
        | Check(reason, SkillCheck skill, _, _, _) -> $"skill:{skill}", reason
        | Check(reason, AbilityCheck ability, _, _, _) -> $"plain:{ability}", reason
        | Check(reason, SavingThrow ability, _, _, _) -> $"save:{ability}", reason
        | Contest(SkillCheck skill, _, _) -> $"skill:{skill}", "contest"
        | Contest(AbilityCheck ability, _, _) -> $"plain:{ability}", "contest"
        | Contest(SavingThrow ability, _, _) -> $"save:{ability}", "contest"
        | Attack _ -> "attack", ""
        | NoRoll _ -> "none", ""
        | Impossible _ -> "impossible", ""
        | other -> (string other).Split(' ')[0], "")

/// What the model would have written where each kind of check begins: the odds from before the grammar, best first.
let wantedAt (tokens: (string * Map<string, float>) list) =
    [ for index, (token, _) in List.indexed tokens do
          if token.Trim('"') = "check" then
              match tokens |> List.skip (index + 1) |> List.tryFind (fun (token, _) -> token |> Seq.exists System.Char.IsLetter) with
              | Some(token, tops) ->
                  let best = tops |> Map.toList |> List.sortByDescending snd |> List.truncate 4 |> List.map (fun (word, odds) -> $"{word} {odds:F2}") |> String.concat ", "
                  $"{token} < {best}"
              | None -> () ]
    |> String.concat "; "

let ask (old: bool) (line: Line) =
    let schema, user = Interpret.interpretRequest line.World (Interpret.view line.World line.Pages) line.Input
    let back (text: string) = if text.Contains "BareAbility" then (if old then text.Replace("BareAbility", "AbilityCheck") else text) else failwith "no plain check"
    let schema, system = back schema, back Prompts.interpreter

    if dry then
        Error $"{schema.Length} {system.Length} {user.Length}"
    else
        (Llm.jsonWithLogprobs http Llm.defaults system user "Interpretation" schema 800 CancellationToken.None).Result
        |> fst
        |> Result.bind (fun reply ->
            Json.deserialize<Interpretation> reply.Text
            |> Result.map (fun answer -> written line.Actor answer.Actions, wantedAt reply.Tokens))

if not dry then
    (ModelGuard.detect "before the replay").Result |> ignore

let lines = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, $"{setName}.tsv")) |> Array.map lineOf |> Array.toList

let results =
    [ for repeat in 1..repeats do
          for index, line in List.indexed lines do
              // Turn about, so neither arm always finds the prompt cache warm.
              for old in (if (index + repeat) % 2 = 0 then [ true; false ] else [ false; true ]) do
                  let arm = if old then "head" else "new"

                  match ask old line with
                  | Error error ->
                      printfn "ERROR %s %s: %s" arm line.Where error
                      (arm, repeat, line.Label, [])
                  | Ok(kinds, odds) ->
                      let shown = kinds |> List.map (fun (kind, reason) -> $"{kind} ({reason})") |> String.concat " + "
                      printfn "%s\t%d\t%s\t%s\t%s\t%s\t%s\t%s" arm repeat line.Label line.Where line.Actor line.Input shown odds
                      (arm, repeat, line.Label, kinds) ]

let body = set [ "Athletics"; "Acrobatics" ]
let skillsOf (label: string) = if label.StartsWith "skill:" then Set.ofArray (label.Substring(6).Split '|') else Set.empty
let isPlain (kind: string, _) = kind.StartsWith "plain:"
let isSave (kind: string, _) = kind.StartsWith "save:"
let isSkill (kind: string, _) = kind.StartsWith "skill:"
let rolls (kind: string, reason) = isPlain (kind, reason) || isSkill (kind, reason) || kind = "attack" || isSave (kind, reason)
let names (_, reason: string) = [ "athletics"; "acrobatics" ] |> List.exists (reason.ToLowerInvariant().StartsWith)

for arm in [ "head"; "new" ] do
    for repeat in 1..repeats do
        // A line whose answer failed or gave the hero no act stays in its group, as one that did not roll.
        let own = results |> List.filter (fun (of', at, _, kinds) -> of' = arm && at = repeat) |> List.map (fun (_, _, label, kinds) -> label, kinds)
        let count group test = group |> List.filter (snd >> List.exists test) |> List.length
        let bodies = own |> List.filter (fun (label, _) -> not (skillsOf label).IsEmpty && Set.isSubset (skillsOf label) body)
        let others = own |> List.filter (fun (label, _) -> not (skillsOf label).IsEmpty && not (Set.isSubset (skillsOf label) body))
        let force = own |> List.filter (fun (label, _) -> label = "force")
        let easy = own |> List.filter (fun (label, _) -> label = "none")
        let right (group: (string * (string * string) list) list) = group |> List.filter (fun (label, kinds) -> kinds |> List.exists (fun (kind, _) -> skillsOf label |> Set.exists (fun skill -> kind = $"skill:{skill}"))) |> List.length

        printfn
            "TOTAL %s r%d | body %d: plain %d, right skill %d, save %d, no roll %d | reason names a skill %d, written plain %d | force %d: plain %d, skill Athletics %d, save %d, no roll %d | other skills %d: right %d, plain %d | none %d: rolls %d, plain %d | no act or no answer %d"
            arm repeat
            bodies.Length (count bodies isPlain) (right bodies) (count bodies isSave) (bodies |> List.filter (snd >> List.exists rolls >> not) |> List.length)
            (count own names) (count own (fun kind -> names kind && isPlain kind))
            force.Length (count force isPlain) (count force (fun (kind, _) -> kind = "skill:Athletics")) (count force isSave) (force |> List.filter (snd >> List.exists rolls >> not) |> List.length)
            others.Length (right others) (count others isPlain)
            easy.Length (count easy rolls) (count easy isPlain)
            (own |> List.filter (snd >> List.isEmpty) |> List.length)
