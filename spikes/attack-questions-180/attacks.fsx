// #180: party attacks on turn pages (not round pages) of saved story runs, and what became of them. The gate's dev
// counter (docs/design/attack-questions.md section 4). Reads pages.jsonl only; no model.
// Usage: dotnet fsi attacks.fsx <run folder> [...]   (one report per run, then the runs pooled)
// An attack is a party member's Attack action, or (with #180) their Impossible whose reason starts with
// AttackChoice.NobodyMark: an attack the question aimed at NOBODY (counted as "nobody", a refusal with a true reason).
open System
open System.IO
open System.Text.Json

let nobodyMark = "no attack is made: nobody here is its target"

type Attack =
    { Run: string
      Story: string
      Input: string
      Intent: string
      Actor: string
      Target: string // "" for an attack aimed at nobody
      Weapon: string
      Outcome: string } // "rolled", "nobody", "refused: <reason>", "none"

let text (element: JsonElement) (name: string) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string
    | _ -> ""

let attacksIn (run: string) =
    let lines =
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.filter ((<>) "")
        |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)
        |> Array.toList

    let story (line: JsonElement) =
        $"""{text line "Scenario"}-s{line.GetProperty("Seed").GetRawText()}"""

    let party =
        lines
        |> List.collect (fun line ->
            [ for event in line.GetProperty("Page").GetProperty("Events").EnumerateArray() do
                  match event.TryGetProperty "CharacterCreated" with
                  | true, created when text created "Kind" = "PlayerCharacter" -> yield story line, text created "Id"
                  | _ -> () ])
        |> Set.ofList

    lines
    |> List.collect (fun line ->
        let page = line.GetProperty "Page"

        let roundPage =
            match page.TryGetProperty "Round" with
            | true, round -> round.ValueKind <> JsonValueKind.Null
            | _ -> false

        let rolls = [ for roll in page.GetProperty("Rolls").EnumerateArray() -> roll ]

        // The first Refused or Attacked roll of this actor on the page.
        let outcomeOf (actor: string) =
            rolls
            |> List.tryPick (fun roll ->
                match roll.TryGetProperty "Refused", roll.TryGetProperty "Attacked" with
                | (true, refused), _ when text refused "actor" = actor -> Some $"""refused: {text refused "reason"}"""
                | _, (true, attacked) when text attacked "attacker" = actor -> Some "rolled"
                | _ -> None)
            |> Option.defaultValue "none"

        if roundPage then
            []
        else
            [ for action in page.GetProperty("Actions").EnumerateArray() do
                  let actor = text action "Actor"
                  let kind = action.GetProperty "Kind"

                  if party.Contains(story line, actor) && kind.ValueKind = JsonValueKind.Object then
                      let entry target weapon outcome =
                          { Run = Path.GetFileName(run.TrimEnd('/', '\\'))
                            Story = story line
                            Input = text page "Input"
                            Intent = text action "Intent"
                            Actor = actor
                            Target = target
                            Weapon = weapon
                            Outcome = outcome }

                      match kind.TryGetProperty "Attack", kind.TryGetProperty "Impossible" with
                      | (true, attack), _ -> yield entry (text attack "target") (text attack "weapon") (outcomeOf actor)
                      | _, (true, refused) when (text refused "reason").StartsWith nobodyMark -> yield entry "" "" "nobody"
                      | _ -> () ])

/// A refusal reason in a few classes.
let classOf (attack: Attack) =
    let outcome = attack.Outcome

    if outcome = "rolled" || outcome = "nobody" || outcome = "none" then outcome
    elif attack.Target = attack.Actor then "refused: self"
    elif outcome.Contains "a companion" then "refused: companion"
    elif outcome.Contains "is not hostile" then "refused: not hostile"
    elif outcome.Contains "is not here" then "refused: not here"
    elif outcome.Contains "already dead" then "refused: dead"
    else "refused: other"

let report (label: string) (attacks: Attack list) =
    let selfTarget = attacks |> List.filter (fun attack -> attack.Target = attack.Actor) |> List.length
    let refused = attacks |> List.filter (fun attack -> attack.Outcome.StartsWith "refused") |> List.length
    printfn "== %s: party attacks %d, self-target %d, refused %d" label attacks.Length selfTarget refused
    attacks |> List.countBy classOf |> List.sort |> List.iter (fun (kind, count) -> printfn "  %-22s %d" kind count)

    for line, mark in [ "gull", "the stone at the gull"; "shoots at shadows", "Pip shoots at shadows" ] do
        let plays =
            attacks |> List.filter (fun attack -> attack.Input.Contains(line, StringComparison.OrdinalIgnoreCase))

        printfn "  %s: %s" mark (plays |> List.countBy classOf |> List.map (fun (kind, count) -> $"{kind} {count}") |> String.concat ", ")

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let all = runs |> List.map (fun run -> run, attacksIn run)

for run, attacks in all do
    report (Path.GetFileName(run.TrimEnd('/', '\\'))) attacks

    // Every attack, for the hand read (redirects onto someone not hostile show as rolled on a non-foe).
    for attack in attacks do
        printfn
            "   %s | %s | %s -> %s (%s) | %s"
            attack.Story
            attack.Intent
            attack.Actor
            (if attack.Target = "" then "NOBODY" else attack.Target)
            attack.Weapon
            attack.Outcome

if all.Length > 1 then
    report "pooled" (all |> List.collect snd)
