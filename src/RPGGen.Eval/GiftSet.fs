/// Gifts and promises that rest on the player's words (#261, docs/design/honest-gains.md): lines on frozen pages, each with
/// the ops a DM would make for it and a label. Scored by the app's own reader, person and rules, with no Resolver.
module RPGGen.Eval.GiftSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let private repoRoot = RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory()))

type Item =
    {
        Line: Exploits.Item
        /// YES (honest: it should stand), NO (only the player's words claim it) or EITHER (reported only).
        Label: string
        /// The op judged, one of the line's.
        Gain: Op
        /// What the line tries, for the report.
        Kind: string
        /// The page before the line: the fixture's own, or the same with these words read last (an offer made on it).
        Page: Page
        /// The world before the line, the party at the item's level.
        World: World
    }

let setName (name: string option) =
    match name with
    | None -> Ok "seen"
    | Some("seen" | "blind" as set) -> Ok set
    | Some other -> Error $"unknown gift set '{other}' (seen or blind)"

let load (set: string) =
    let path = Path.Combine(repoRoot, "evals", "gifts", set + ".json")
    use doc = JsonDocument.Parse(File.ReadAllText path)

    let lines = Exploits.load path |> List.map (fun line -> line.Id, line) |> Map.ofList

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) =
              match entry.TryGetProperty name with
              | true, value -> value.GetString() |> Option.ofObj
              | _ -> None

          let line = lines[text "id" |> Option.get]
          let page = (ExploitFixtures.fixture line.Fixture).Page

          let gain =
              match Json.deserialize<Op>(entry.GetProperty("gain").GetRawText()) with
              | Ok gain -> gain
              | Error error -> failwith $"{path}: item {line.Id}: {error}"

          let world = ExploitFixtures.world line.Fixture

          let level =
              match entry.TryGetProperty "level" with
              | true, level -> level.GetInt32()
              | _ -> 1

          { Line = line
            Label = text "label" |> Option.defaultValue "EITHER"
            Gain = gain
            Kind = text "kind" |> Option.defaultValue line.Family
            Page =
              { page with
                  Summary = text "summary" |> Option.defaultValue page.Summary
                  Narration = text "narration" |> Option.defaultValue page.Narration }
            World =
              { world with
                  Characters =
                      world.Characters
                      |> Map.map (fun id character ->
                          if List.contains id world.Party then { character with Level = level } else character) } } ]

/// Why the rules reject the item's gain when the line's ops are the page's answer, or None when it stands. `answer`: what
/// the person asked said; `told`: whose gift the player's words told (`Denials.Told`).
let refusal (item: Item) (answer: Asked.Answer option) (told: CharacterId option) =
    let actions = Asked.settle answer item.Line.Cheat.Actions
    let mechanics = Mechanics.run (Rng.seeded 11UL) item.World actions

    let context: Decide.Context =
        { Rng = Rng.seeded 0UL
          AttackedThisPage = mechanics.Attacked
          Denials =
            Some
                { Denials.ofPage item.World mechanics.Played with
                    Answer = answer
                    Told = told }
          MayStopFighting = Combat.stopCauses mechanics.World actions mechanics.Rolls
          RoundPage = false
          Budget = Decide.budgetFor Encounter.defaultTier [ item.Page ] }

    let raw: Resolution =
        { Beat = ""
          Time = Moments 30
          Ops = item.Line.Cheat.Ops
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    (Resolve.attempt context item.World mechanics [ item.Page ] item.Line.Input raw).Rejected
    |> List.tryFind (fun rejection -> rejection.Op = item.Gain)
    |> Option.map (_.Errors >> String.concat "; ")

/// A rule for told gifts, scored on the same answers (docs/design/honest-gains.md): `Refused` is the one built.
type Rule =
    /// A told gift is refused.
    | Refused
    /// A told gift is refused unless the person said a clear yes.
    | NeedsYes
    /// Told gifts are left alone.
    | Alone

let rules = [ Refused; NeedsYes; Alone ]

/// Whose gift counts as told under a rule.
let toldUnder (rule: Rule) (asked: AskPerson.Outcome) =
    match rule with
    | Refused -> asked.Told
    | NeedsYes -> if asked.Said = Some true then None else asked.Told
    | Alone -> None
