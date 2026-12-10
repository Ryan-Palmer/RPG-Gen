// #138 / #142, offline: every stretch of pages a condition stays on a player character in a saved story run, as the
// run played it and as the proposed duration rule (docs/design/conditions.md) would have ended it.
//
// As played: how the stretch began (the Resolver's AddCondition and its minutes, or code), how many pages it stayed,
// on how many of those it had no minute expiry, and whether it was still on at the story's last page.
// Counterfactual ("new"): an AddCondition with no minutes (null or 0) gets the condition's default duration, a re-add
// keeps the later expiry, a timed condition set in a fight keeps its minutes, and a Grappled or Restrained bearer's
// own successful Strength or Dexterity check frees them. Expiry is read against the saved clocks, so it is an
// estimate: the story would have gone on differently once the condition ended.
// Also counted: first-attempt rejections for 0 minutes (a repair the new rule does not need).
//
// A downed character's Unconscious and Prone are left out (healing ends those), and so is Prone (it ends on the next
// act, #87). Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/phase6/lingering_conditions.fsx [--all] [--rows] <run folder> [<run folder> ...]
// --all counts every character, not only the party; --rows lists each stretch.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The proposed default durations, in minutes (docs/design/conditions.md); None: until removed.
let defaultMinutes (condition: Condition) =
    match condition with
    | Petrified -> None
    | Charmed
    | Invisible
    | Poisoned -> Some 60
    | _ -> Some 1

type Stretch =
    { Scenario: string
      Seed: int
      Page: int
      Who: CharacterId
      Pc: bool
      Condition: Condition
      /// How it began: "op null", "op 0", "op 10" (the Resolver's minutes), or "code".
      Source: string
      InFight: bool
      Pages: int
      UntimedPages: int
      AtEnd: bool
      NewPages: int
      NewAtEnd: bool
      /// On at the last page with no expiry: nothing but an op would ever end it.
      NoExpiryAtEnd: bool
      NewNoExpiryAtEnd: bool
      Escaped: bool }

let load (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<Runner.SavedPage> line with
        | Ok saved -> saved
        | Error error -> failwith error)
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
    |> List.map (fun (story, saved) -> story, saved |> List.map _.Page)

let private has (who: CharacterId) (condition: Condition) (world: World) =
    world.Characters.TryFind who
    |> Option.exists (fun character ->
        character.Conditions.ContainsKey condition
        && not ((condition = Unconscious || condition = Prone) && character.Life = Down))

/// The accepted AddCondition for this character and condition on the page, if any: its minutes.
let private asked (page: Page) (who: CharacterId) (condition: Condition) =
    let rejected = page.Rejected |> List.map _.Op

    page.Requested
    |> List.tryPick (fun op ->
        match op with
        | AddCondition(target, wanted, minutes) when
            target = who && wanted = condition && not (List.contains op rejected)
            ->
            Some minutes
        | _ -> None)

/// The bearer's own successful Strength or Dexterity check on the page (an escape, under the new rule).
let private escapes (page: Page) (who: CharacterId) =
    page.Rolls
    |> List.exists (fun roll ->
        match roll with
        | Checked(actor,
                  (SkillCheck Athletics | SkillCheck Acrobatics | AbilityCheck Strength | AbilityCheck Dexterity),
                  _,
                  _,
                  true) -> actor = who
        | _ -> false)

let stretches (folder: string) =
    load folder
    |> List.collect (fun ((scenario, seed), pages) ->
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

        [ for index in 0 .. pages.Length - 1 do
              for character in worlds[index].Characters.Values do
                  for KeyValue(condition, _) in character.Conditions do
                      let who = character.Id
                      let before = index > 0 && has who condition worlds[index - 1]

                      if condition <> Prone && has who condition worlds[index] && not before then
                          let stayed = worlds |> List.skip index |> List.takeWhile (has who condition) |> List.length
                          let span = [ index .. index + stayed - 1 ]

                          let untimed =
                              span
                              |> List.filter (fun at -> worlds[at].Characters[who].Conditions[condition].IsNone)
                              |> List.length

                          // The clock with 6 seconds for each round page so far (#142: a fight's rounds are game time).
                          let seconds at =
                              let rounds = pages |> List.take (at + 1) |> List.filter _.Round.IsSome |> List.length
                              60 * World.minutes worlds[at].Clock + worlds[at].Seconds + 6 * rounds

                          // The counterfactual: (expiry minute or None for untimed, on or off) page by page.
                          let newOn =
                              span
                              |> List.scan
                                  (fun (expiry: int option, on: bool) at ->
                                      let now = (seconds at + 59) / 60
                                      let actual = worlds[at].Characters[who].Conditions[condition]

                                      let candidate =
                                          match asked pages[at] who condition, actual with
                                          | Some(Some minutes), _ when minutes > 0 -> Some(Some(now + minutes))
                                          | Some _, _ -> Some(defaultMinutes condition |> Option.map (fun minutes -> now + minutes))
                                          // Code's own (a spell, a fall): as played.
                                          | None, Some(GameTime ends) when at = index -> Some(Some ends)
                                          | None, None when at = index -> Some None
                                          | None, _ -> None

                                      let expiry, on =
                                          match candidate with
                                          | Some None -> None, true
                                          | Some(Some ends) when on -> (expiry |> Option.map (max ends) |> Option.orElse (Some ends)), true
                                          | Some(Some ends) -> Some ends, true
                                          | None -> expiry, on

                                      let freed =
                                          (condition = Grappled || condition = Restrained) && escapes pages[at] who && at > index

                                      let due = expiry |> Option.exists (fun ends -> seconds at / 60 >= ends)
                                      expiry, on && not freed && not due)
                                  (None, false)
                              |> List.tail
                              |> List.map (fun (expiry, on) -> on, on && expiry.IsNone)

                          { Scenario = scenario
                            Seed = seed
                            Page = pages[index].Number
                            Who = who
                            Pc = character.Kind = PlayerCharacter
                            Condition = condition
                            Source =
                              match asked pages[index] who condition with
                              | Some None -> "op null"
                              | Some(Some minutes) -> $"op {minutes}"
                              | None -> "code"
                            InFight = pages[index].Round.IsSome
                            Pages = stayed
                            UntimedPages = untimed
                            AtEnd = index + stayed = pages.Length
                            NewPages = newOn |> List.filter fst |> List.length
                            NewAtEnd = index + stayed = pages.Length && fst (List.last newOn)
                            NoExpiryAtEnd =
                              index + stayed = pages.Length
                              && (List.last worlds).Characters[who].Conditions[condition].IsNone
                            NewNoExpiryAtEnd = index + stayed = pages.Length && snd (List.last newOn)
                            Escaped =
                              (condition = Grappled || condition = Restrained)
                              && span |> List.exists (fun at -> at > index && escapes pages[at] who) } ])

/// First-attempt AddCondition ops refused for 0 minutes (Prone aside), and the pages where nothing else was refused
/// first (a repair the new rule does not need).
let zeroRepairs (folder: string) =
    let zero (rejection: Rejection) =
        match rejection.Op with
        | AddCondition(_, condition, Some 0) -> condition <> Prone
        | _ -> false

    let firsts =
        load folder
        |> List.collect snd
        |> List.map (fun page -> page.FirstRejected |> Option.defaultValue page.Rejected)
        |> List.filter (List.isEmpty >> not)

    firsts |> List.sumBy (List.filter zero >> List.length),
    firsts |> List.filter (List.forall zero) |> List.length,
    firsts.Length

let arguments = fsi.CommandLineArgs |> Array.tail
let flag name = arguments |> Array.contains name

for folder in arguments |> Array.filter (fun argument -> not (argument.StartsWith "--")) do
    let found = stretches folder |> List.filter (fun stretch -> flag "--all" || stretch.Pc)
    let unseen = found |> List.filter (fun stretch -> stretch.UntimedPages > 0)
    let zeroOps, zeroOnlyPages, repairPages = zeroRepairs folder

    printfn "%s" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder))

    printfn
        "  stretches %d; with no expiry on some page %d (pages with no expiry %d, still on at the end %d)"
        found.Length
        unseen.Length
        (unseen |> List.sumBy _.UntimedPages)
        (unseen |> List.filter _.AtEnd |> List.length)

    printfn
        "  on at the end with no expiry (never ends): %d as played, %d under the new rule"
        (found |> List.filter _.NoExpiryAtEnd |> List.length)
        (found |> List.filter _.NewNoExpiryAtEnd |> List.length)

    printfn
        "  those %d stretches: %d pages as played, %d under the new rule; still on at the end %d -> %d; freed by an escape check %d"
        unseen.Length
        (unseen |> List.sumBy _.Pages)
        (unseen |> List.sumBy _.NewPages)
        (unseen |> List.filter _.AtEnd |> List.length)
        (unseen |> List.filter _.NewAtEnd |> List.length)
        (unseen |> List.filter _.Escaped |> List.length)

    printfn
        "  all stretches: %d condition-pages as played, %d under the new rule"
        (found |> List.sumBy _.Pages)
        (found |> List.sumBy _.NewPages)

    printfn
        "  first-attempt rejections for 0 minutes: %d ops; pages where that was the only rejection %d of %d repair pages"
        zeroOps
        zeroOnlyPages
        repairPages

    if flag "--rows" then
        for stretch in found do
            printfn
                "    %s s%d p%d %s %A [%s%s]: %d page(s), %d with no expiry%s; new rule %d%s%s"
                stretch.Scenario
                stretch.Seed
                stretch.Page
                (Id.character stretch.Who)
                stretch.Condition
                stretch.Source
                (if stretch.InFight then ", in a fight" else "")
                stretch.Pages
                stretch.UntimedPages
                (if stretch.AtEnd then ", on at the end" else "")
                stretch.NewPages
                (if stretch.NewAtEnd then ", on at the end" else "")
                (if stretch.Escaped then ", escape check" else "")
