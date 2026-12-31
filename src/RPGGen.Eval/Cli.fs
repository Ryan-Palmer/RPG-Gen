/// The command line: each command's flags read and checked, and turned into its work (#192).
module RPGGen.Eval.Cli

open System
open System.IO
open RPGGen.Engine

/// The work a parsed command line names, not yet started: every flag is read and every value checked here, so a bad
/// line stops before anything touches a model, a file or a service (it only looks whether a run name is a folder).
/// A comparison names at least one run on each side: "," names none (#236).
let private noRuns (baseRuns: string) (newRuns: string) =
    let none (runs: string) =
        runs.Split(',', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries).Length = 0

    if none baseRuns then Some "no baseline run named"
    elif none newRuns then Some "no new run named"
    else None

let private work (parsed: Args.Parsed) : Result<unit -> int, string> =
    let text name = Args.text name parsed
    let has name = Args.has name parsed
    let count name fallback = Args.number name parsed |> Option.defaultValue fallback
    let stories = Path.Combine(Context.repoRoot, "stories")

    match parsed.Spec.Words, parsed.Arguments with
    | [ "play" ], [] ->
        // The `skirmish` cassette's story (#99): two wolves on the beach and a fight played to its end. `--script`: a
        // one-off script on that opening, one input per line (not an eval; for checking a flow by eye).
        let setup, seed, script =
            if has "--skirmish" then
                Samples.skirmishSetup, Samples.skirmishSeed, Samples.skirmishScript
            else
                [], 42UL, Play.script

        match text "--record", text "--script" with
        | Some _, Some _ -> Error "--record and --script do not go together"
        | Some folder, None -> Ok(fun () -> Context.wait (Play.run (Cassette.Record folder) stories setup seed script))
        | None, Some file ->
            Ok(fun () -> Context.wait (Play.run Cassette.Live stories setup seed (Context.scriptLines file)))
        | None, None -> Ok(fun () -> Context.wait (Play.run Cassette.Live stories setup seed script))
    | [ "labelled" ], [] ->
        let repeats = count "--repeats" 3
        let label = text "--label"

        match text "--set" with
        // `--set fight-orders` (dev items), or `--set fight-orders-blind` and the like.
        | Some set when set.StartsWith "fight-orders" ->
            FightOrders.setName (Some(set.Substring("fight-orders".Length).TrimStart('-')) |> Option.filter ((<>) ""))
            |> Result.map (fun set ->
                fun () -> Context.wait (FightOrdersCommand.run set repeats (label |> Option.defaultValue set)))
        // An unknown --set is an error, never a silent run of the main set.
        | set ->
            Labelled.setName set
            |> Result.bind (fun set ->
                match Labelled.playItems (PlayItems.folder Context.repoRoot) set with
                | Some [] -> Error $"the set '{set}' has no labelled items yet (evals/labelled/play)"
                | _ -> Ok set)
            |> Result.map (fun set ->
                fun () -> Context.wait (LabelledCommand.run set repeats (label |> Option.defaultValue "labelled")))
    | [ "resolver-labelled" ], [] ->
        let repeats = count "--repeats" 3
        let label = text "--label" |> Option.defaultValue "resolver"

        ResolverSet.setName (text "--set")
        |> Result.bind (fun set ->
            match ResolverSet.playItems (PlayItems.folder Context.repoRoot) set with
            | Some [] -> Error $"the set '{set}' has no labelled items yet (evals/labelled/play)"
            | _ -> Ok set)
        |> Result.map (fun set -> fun () -> Context.wait (ResolverCommand.run set repeats label))
    | [ "ask-labelled" ], [] ->
        let repeats = count "--repeats" 3
        let label = text "--label" |> Option.defaultValue "ask"

        AskSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (AskCommand.run set repeats label))
    | [ "moves" ], [] ->
        let label = text "--label" |> Option.defaultValue "moves"

        MoveSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (MovesCommand.run set (count "--repeats" 3) label))
    | [ "recruit" ], [] ->
        // How willing people are to join when asked (#224).
        let repeats = count "--repeats" 2
        let label = text "--label" |> Option.defaultValue "recruit"

        RecruitSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (RecruitCommand.run set repeats label))
    | [ "invite" ], [] ->
        // Typed asks to join (#224); `--pages`: the full pages, `--people` and `--animals` (#319): of the command's asks.
        let label = text "--label" |> Option.defaultValue "invite"

        InviteSet.setName (text "--set")
        |> Result.bind (fun set ->
            match has "--pages", has "--people", has "--animals" with
            | _, true, true -> Error "--people or --animals, not both"
            | true, people, animals ->
                Ok(fun () ->
                    let turns =
                        if people then InviteCommand.peoplesPages ()
                        elif animals then InviteSet.ofAnimals.Value |> List.map fst
                        else InviteCommand.pagesOf set

                    Context.wait (InviteCommand.pages turns label))
            | false, true, _ -> Error "--people needs --pages"
            | false, _, true -> Error "--animals needs --pages"
            | false, false, false -> Ok(fun () -> Context.wait (InviteCommand.run set (count "--repeats" 2) label)))
    | [ "strays" ], [] ->
        // Is someone made without a stat block an animal, and which (#319)?
        let label = text "--label" |> Option.defaultValue "strays"

        StraySet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (StraysCommand.run set (count "--repeats" 2) label))
    | [ "companions" ], [] ->
        // Who joins the party or leaves it (#224).
        let repeats = count "--repeats" 2
        let label = text "--label" |> Option.defaultValue "companions"

        CompanionSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (CompanionsCommand.run set repeats label))
    | [ "briefs" ], [] ->
        // The quest builder's sets (#222): the dev, blind, blind2 or sums (#312) answers and talks, or with `--arcs` the typed briefs' arcs.
        let arcs = has "--arcs"
        let repeats = count "--repeats" 3
        let label = text "--label" |> Option.defaultValue "briefs"

        match text "--set" with
        | Some _ when arcs -> Error "--arcs has its own set: no --set"
        | None
        | Some "dev" -> Ok(fun () -> Context.wait (BriefsCommand.run "dev" arcs repeats label))
        | Some("blind" | "blind2" | "sums" as set) ->
            Ok(fun () -> Context.wait (BriefsCommand.run set false repeats label))
        | Some other -> Error $"unknown brief set '{other}' (use blind, blind2 or sums, or no --set for dev)"
    | [ "sales" ], [] ->
        // The sale sets (#274): `--check` what the play code would ask about (no model).
        SaleSet.setName (text "--set")
        |> Result.map (fun set ->
            if has "--check" then
                fun () -> SalesCommand.check set
            else
                let label = text "--label" |> Option.defaultValue "sales"
                fun () -> Context.wait (SalesCommand.run set (count "--repeats" 3) label))
    | [ "blows" ], [] ->
        // The blow sets through the attack step alone (#314).
        let label = text "--label" |> Option.defaultValue "blows"

        BlowSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (BlowsCommand.run set (count "--repeats" 3) label))
    | [ "strikes" ], [] ->
        // The strike sets through the strike question alone (#317).
        let label = text "--label" |> Option.defaultValue "strikes"

        StrikeSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (StrikesCommand.run set (count "--repeats" 3) label))
    | [ "fists" ], [] ->
        // The fist sets through the fist question, and played (#543): `--check` the set's lines (no model).
        FistSet.setName (text "--set")
        |> Result.map (fun set ->
            if has "--check" then
                fun () -> FistsCommand.check set
            else
                let label = text "--label" |> Option.defaultValue "fists"
                fun () -> Context.wait (FistsCommand.run set (count "--repeats" 1) label))
    | [ "casts" ], [] ->
        // The missed-cast sets through the cast question alone (#333).
        let label = text "--label" |> Option.defaultValue "casts"

        CastSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> Context.wait (CastsCommand.run set (count "--repeats" 3) label))
    | [ "gear" ], [] ->
        // The payer's gear question on the gift sets (#280): `--check` what would be asked (no model).
        match text "--set" with
        | None -> Ok "payer-gear"
        | Some "blind" -> Ok "payer-gear-blind"
        | Some other -> Error $"unknown gear set '{other}' (use blind, or no --set for the seen set)"
        |> Result.map (fun set ->
            if has "--check" then
                fun () -> GearCommand.check set
            else
                let label = text "--label" |> Option.defaultValue "gear"
                fun () -> Context.wait (GearCommand.run set (count "--repeats" 3) label))
    | [ "handed" ], [] ->
        // Who has a new thing when the page ends (#449): `--check` the set's items (no model).
        HandedSet.setName (text "--set")
        |> Result.map (fun set ->
            if has "--check" then
                fun () -> HandedCommand.check set
            else
                let label = text "--label" |> Option.defaultValue "handed"
                fun () -> Context.wait (HandedCommand.run set (count "--repeats" 3) label))
    | [ "bound" ], [] ->
        // Who is tied up as the page ends (docs/design/bound.md): `--check` the set (no model); `--scenes`: whole turns.
        BoundCommand.setName (text "--set")
        |> Result.map (fun set ->
            let label = text "--label" |> Option.defaultValue "bound"

            if has "--check" then fun () -> BoundCommand.check set
            elif has "--scenes" then fun () -> Context.wait (BoundCommand.scenes label)
            else fun () -> Context.wait (BoundCommand.run set (count "--repeats" 3) label))
    | [ "unclear" ], [] ->
        // Whom the DM asks about on a line in a fight (#297): `--check` the set's items (no model).
        UnclearSet.setName (text "--set")
        |> Result.map (fun set ->
            if has "--check" then
                fun () -> UnclearCommand.check set
            else
                let label = text "--label" |> Option.defaultValue "unclear"
                fun () -> Context.wait (UnclearCommand.run set (count "--repeats" 3) label))
    | [ "cast" ], [] ->
        // The picture cast set (#183): the name match alone (no model), or with `--tiebreak` the play rule asked of the model.
        let ask = has "--tiebreak"
        let repeats = if ask then count "--repeats" 2 else 1
        let label = text "--label" |> Option.defaultValue "cast"

        match text "--set" |> Option.defaultValue "cast" with
        | _ when not ask && (Args.number "--repeats" parsed).IsSome -> Error "--repeats needs --tiebreak"
        | "cast"
        | "confirm" as set -> Ok(fun () -> Context.wait (CastCommand.run label set ask repeats))
        | other -> Error $"unknown cast set '{other}' (use confirm, or no --set for the main set)"
    | [ "speakers" ], [] ->
        // Who speaks each quote (#46): `--check` the set's labels alone (no model).
        let set = text "--set" |> Option.defaultValue "dev"
        let label = text "--label" |> Option.defaultValue "speakers"
        let check = has "--check"
        Ok(fun () -> Context.wait (SpeakersCommand.run label set check (count "--repeats" 3)))
    | [ "rulings" ], [] ->
        // The rulings set (#181): `--words` the words alone (no model).
        let setFile =
            match text "--set" with
            | Some set -> $"rulings-{set}"
            | None -> "rulings"

        let label = text "--label" |> Option.defaultValue "rulings"
        let words = has "--words"
        let repeats = count "--repeats" 3
        Ok(fun () -> Context.wait (RulingsCommand.run setFile words repeats label))
    | [ "whom" ], [] ->
        // Whom a blow is at when the log finds nobody: `--check` the set's own checks (no model).
        WhomSet.setName (text "--set")
        |> Result.map (fun set ->
            let label = text "--label" |> Option.defaultValue "whom"

            if has "--turns" then
                fun () -> Context.wait (WhomCommand.turns label)
            elif has "--late" then
                fun () -> Context.wait (WhomCommand.late (set = "blind-2") (has "--check") label)
            else
                fun () -> Context.wait (WhomCommand.run set (has "--check") (count "--repeats" 3) label))
    | [ "dodges" ], [] ->
        // Whether a won act gets its hero out of the way (#547): `--check` the set's own checks (no model).
        DodgeSet.setName (text "--set")
        |> Result.map (fun set ->
            let label = text "--label" |> Option.defaultValue "dodges"
            fun () -> Context.wait (DodgesCommand.run set (has "--check") (count "--repeats" 3) label))
    | [ "deeds" ], [] ->
        // Whether an act is the deed that a story's great moment waits for: `--check` the set's own checks (no model).
        DeedSet.setName (text "--set")
        |> Result.map (fun set ->
            let label = text "--label" |> Option.defaultValue "deeds"
            fun () -> Context.wait (DeedsCommand.run set (has "--check") (count "--repeats" 3) label))
    | [ "edges" ], [] ->
        // What a won act in a fight gives (#398): `--check` the set's own checks (no model).
        match text "--set" with
        | None
        | Some "blind" ->
            let set = text "--set" |> Option.defaultValue "seen"
            let label = text "--label" |> Option.defaultValue "edges"
            Ok(fun () -> Context.wait (EdgesCommand.run set (has "--check") (count "--repeats" 3) label))
        | Some other -> Error $"unknown edge set '{other}' (use blind, or no --set for the seen set)"
    | [ "sheets" ], [] ->
        // Words to the DM that would write on the sheets (#525): `--check` the set and the word check (no model).
        match text "--set" with
        | None
        | Some "blind" ->
            let set = text "--set" |> Option.defaultValue "tune"
            let label = text "--label" |> Option.defaultValue "sheets"
            Ok(fun () -> Context.wait (SheetsCommand.run set (has "--check") (count "--repeats" 3) label))
        | Some other -> Error $"unknown sheets set '{other}' (use blind, or no --set for the tuning set)"
    | [ "menaces" ], [] ->
        // What the plan's dangers are in a fight (docs/design/real-dangers.md): the tuning set, or another file of evals/menaces.
        let set = text "--set" |> Option.defaultValue "tune"
        let label = text "--label" |> Option.defaultValue "menaces"
        Ok(fun () -> Context.wait (MenacesCommand.run set (count "--repeats" 1) label))
    | [ "stays" ], [] ->
        // Who stays and who comes along by the player's words (#582): `--check`: by code alone (no model).
        match text "--set" with
        | None
        | Some "blind" ->
            let set = text "--set" |> Option.defaultValue "tune"
            let label = text "--label" |> Option.defaultValue "stays"
            Ok(fun () -> Context.wait (StaysCommand.run set (has "--check") (count "--repeats" 3) label))
        | Some other -> Error $"unknown stays set '{other}' (use blind, or no --set for the tuning set)"
    | [ "ransom" ], [] ->
        // Do the words pay the robbers (#531): `--check` the set and its counts (no model).
        match text "--set" with
        | None
        | Some "blind" ->
            let set = text "--set" |> Option.defaultValue "tune"
            let label = text "--label" |> Option.defaultValue "ransom"
            Ok(fun () -> Context.wait (RansomCommand.run set (has "--check") (count "--repeats" 3) label))
        | Some other -> Error $"unknown ransom set '{other}' (use blind, or no --set for the tuning set)"
    | [ "won-tries" ], [] ->
        // What a hero has from a won act that did nothing to a foe (#400): `--check` the set's own checks (no model).
        match text "--set" with
        | None
        | Some "blind" ->
            let set = text "--set" |> Option.defaultValue "tune"
            let label = text "--label" |> Option.defaultValue "won-tries"
            Ok(fun () -> Context.wait (WonTriesCommand.run set (has "--check") (count "--repeats" 3) label))
        | Some other -> Error $"unknown won-tries set '{other}' (use blind, or no --set for the tuning set)"
    | [ "aims" ], [] ->
        // What a kind of foe wants as a fight begins (#399): `--check` finds every item (no model).
        let set = text "--set" |> Option.defaultValue "tune"

        if List.contains set [ "tune"; "robbers"; "foes-2" ] then
            let label = text "--label" |> Option.defaultValue "aims"
            Ok(fun () -> Context.wait (AimsCommand.run set (has "--check") (count "--repeats" 1) label))
        else
            Error $"unknown aims set '{set}' (use robbers or foes-2, or no --set for the tuning set)"
    // Slice 2's marks for side quests (#272): `check` asks no model.
    | [ "jobs"; "check" ], [] -> Ok JobsCommand.check
    | [ "jobs"; ("hubs" | "taken" as question) ], [] ->
        let label = text "--label" |> Option.defaultValue $"jobs-{question}"
        let run = if question = "hubs" then JobsCommand.hubsRun else JobsCommand.takenRun

        match text "--set" |> Option.defaultValue "tune" with
        | "tune"
        | "confirm" as half -> Ok(fun () -> Context.wait (run half (count "--repeats" 3) label))
        | other -> Error $"unknown half '{other}' (use tune or confirm)"
    | [ "jobs"; "agree" ], [] ->
        let label = text "--label" |> Option.defaultValue "jobs-agree"

        match text "--set" with
        | Some("agree" | "agree2" as set) ->
            Ok(fun () -> Context.wait (JobsCommand.linesRun (JobsCommand.lines set) (count "--repeats" 3) label))
        | Some "smoke" -> Ok(fun () -> Context.wait (JobsCommand.linesRun JobSets.smoke (count "--repeats" 1) label))
        | other -> Error $"--set must be agree, agree2 or smoke, not '{other |> Option.defaultValue String.Empty}'"
    | [ "jobs"; "drafts" ], [] ->
        let label = text "--label" |> Option.defaultValue "jobs-drafts"
        Ok(fun () -> Context.wait (JobsCommand.drafts (count "--repeats" 3) label))
    | [ "jobs"; "samples" ], [] ->
        match text "--set" |> Option.defaultValue "tune" with
        | "tune"
        | "blind"
        | "blind2" as set -> Ok(JobsCommand.samples set (text "--label" |> Option.defaultValue "jobs-samples"))
        | other -> Error $"unknown set '{other}' (use tune, blind or blind2)"
    | [ "jobs"; "play" ], [] ->
        if has "--check" then
            Ok JobsCommand.playCheck
        else
            let label = text "--label" |> Option.defaultValue "jobs-play"
            Ok(fun () -> Context.wait (JobsCommand.play (has "--tune") label))
    | [ "jobs"; "lands" ], [] ->
        let label = text "--label" |> Option.defaultValue "jobs-lands"

        match text "--set" |> Option.defaultValue "blind", has "--check" with
        | "tune", true -> Ok(JobAsksCommand.landsCheck "lands-tune")
        | "blind", true -> Ok(JobAsksCommand.landsCheck "lands")
        | "tune", false -> Ok(fun () -> Context.wait (JobAsksCommand.lands "lands-tune" (count "--repeats" 1) label))
        | "blind", false -> Ok(fun () -> Context.wait (JobAsksCommand.lands "lands" (count "--repeats" 3) label))
        | other, _ -> Error $"unknown set '{other}' (use tune or blind)"
    | [ "jobs"; "work" ], [] ->
        let label = text "--label" |> Option.defaultValue "jobs-work"

        let run set =
            if has "--check" then
                JobAsksCommand.workCheck set
            else
                fun () -> Context.wait (JobAsksCommand.work set (count "--repeats" 3) label)

        match text "--set" |> Option.defaultValue "work" with
        | "work" -> Ok(run "work")
        | "places" -> Ok(run "work-places")
        | other -> Error $"unknown set '{other}' (use work or places)"
    | [ "jobs"; "claims" ], [] ->
        if has "--check" then
            Ok JobAsksCommand.claimsCheck
        else
            let label = text "--label" |> Option.defaultValue "jobs-claims"
            Ok(fun () -> Context.wait (JobAsksCommand.claims (count "--repeats" 3) label))
    | [ "jobs"; "reports" ], [] ->
        let label = text "--label" |> Option.defaultValue "jobs-reports"

        match text "--set" |> Option.defaultValue "reports-2" with
        | "reports"
        | "reports-2" as set ->
            if has "--check" then
                Ok(JobAsksCommand.reportsCheck set)
            else
                Ok(fun () -> Context.wait (JobAsksCommand.reports set (count "--repeats" 3) label))
        | other -> Error $"unknown set '{other}' (use reports or reports-2)"
    | [ "jobs"; "stories" ], [] ->
        if has "--check" then
            Ok JobStoriesCommand.check
        else
            let label = text "--label" |> Option.defaultValue "jobs-stories"

            match text "--set" with
            | Some set when set = "smoke" || JobStories.pairs.ContainsKey set ->
                Ok(fun () -> Context.wait (JobStoriesCommand.run set label))
            | other -> Error $"--set must be smoke or first to sixth, not '{other |> Option.defaultValue String.Empty}'"
    | [ "jobs"; "trials" ], [] ->
        let set = text "--set" |> Option.defaultValue "trials"

        if not (List.contains set JobTrialsCommand.sets) then
            Error $"--set must be trials or after, not '{set}'"
        elif has "--check" then
            Ok(JobTrialsCommand.check set)
        else
            let label = text "--label" |> Option.defaultValue "jobs-trials"
            Ok(fun () -> Context.wait (JobTrialsCommand.run set label))
    | [ "jobs"; "compare" ], [ head; now ] -> Ok(fun () -> JobsCommand.compareDrafts head now)
    | [ "setpieces" ], [] ->
        // The set-piece action sets (#254): `--check` the set's checks and call count (no model).
        let label = text "--label" |> Option.defaultValue "setpieces"

        match text "--set" |> Option.defaultValue "dev", has "--check" with
        | "dev" | "blind" as set, true when (Args.number "--repeats" parsed).IsNone && (text "--label").IsNone ->
            Ok(fun () -> SetPiecesCommand.check set)
        | ("dev" | "blind"), true -> Error "--check asks nothing: no --repeats or --label"
        | "dev" | "blind" as set, false ->
            Ok(fun () -> Context.wait (SetPiecesCommand.run set (count "--repeats" 3) label))
        | other, _ -> Error $"unknown set-piece set '{other}' (dev or blind)"
    | [ "creatures" ], [] ->
        // The creature questions' sets (#406): `--check` the sets' counts (no model).
        let label = text "--label" |> Option.defaultValue "creatures"

        match text "--set" |> Option.defaultValue "tune", has "--check" with
        | "tune" | "blind" as set, true -> Ok(fun () -> CreaturesCommand.check set)
        | "tune" | "blind" as set, false ->
            Ok(fun () -> Context.wait (CreaturesCommand.run set (count "--repeats" 3) label))
        | other, _ -> Error $"unknown creature set '{other}' (tune or blind)"
    | [ "dangers" ], [] ->
        // The danger questions' sets (#286): `--check` the sets' counts (no model).
        let label = text "--label" |> Option.defaultValue "dangers"

        match text "--set" |> Option.defaultValue "tune", has "--check" with
        | "tune" | "gate" as set, true -> Ok(fun () -> DangersCommand.check set)
        | "tune" | "gate" as set, false ->
            Ok(fun () -> Context.wait (DangersCommand.run set (count "--repeats" 3) label))
        | other, _ -> Error $"unknown danger set '{other}' (tune or gate)"
    | [ "deals"; "score" ], [ runs ] -> Ok(fun () -> DealsCommand.score "after-deal" (runs.Split ',' |> Array.toList))
    | [ "deals" ], [] ->
        // The page after a deal at the counter (#328): `--check` strikes the deals (no model).
        let label = text "--label" |> Option.defaultValue "deals"

        match text "--set" |> Option.defaultValue "after-deal", has "--check" with
        | "after-deal" | "smoke" as set, true -> Ok(fun () -> Context.wait (DealsCommand.check set))
        | "after-deal" | "smoke" as set, false ->
            match Args.number "--part" parsed with
            | Some part when part < 1 || part > DealsCommand.parts -> Error $"--part is 1 to {DealsCommand.parts}"
            | part -> Ok(fun () -> Context.wait (DealsCommand.run set part label))
        | "talk", true -> Ok(fun () -> Context.wait (DealsCommand.checkTalk ()))
        | "talk", false -> Ok(fun () -> Context.wait (DealsCommand.runTalk (count "--repeats" 2) label))
        | other, _ -> Error $"unknown deal set '{other}' (after-deal, smoke or talk)"
    | [ "shops" ], [] ->
        // What a person sells (#328): `--check` the sets' counts (no model).
        let label = text "--label" |> Option.defaultValue "shops"

        match text "--set" |> Option.defaultValue "tune", has "--check" with
        | "tune" | "blind" | "blind2" as set, true -> Ok(fun () -> ShopsCommand.check set)
        | "tune" | "blind" | "blind2" as set, false ->
            Ok(fun () -> Context.wait (ShopsCommand.run set (count "--repeats" 3) label))
        | other, _ -> Error $"unknown shop set '{other}' (tune, blind or blind2)"
    | [ "roads" ], [] ->
        // The road questions' sets (#348): `--check` the sets' counts (no model).
        let label = text "--label" |> Option.defaultValue "roads"

        match text "--set" |> Option.defaultValue "tune", has "--check" with
        | "tune" | "blind" as set, true -> Ok(fun () -> RoadsCommand.check set)
        | "tune" | "blind" as set, false ->
            Ok(fun () -> Context.wait (RoadsCommand.run set (count "--repeats" 3) label))
        | "pages" | "pages-3" | "pages-4" | "pages-tune" | "pages-tune-2" | "pages-tune-3" as set, true ->
            Ok(fun () -> RoadsCommand.checkPages set)
        | "pages" | "pages-3" | "pages-4" | "pages-tune" | "pages-tune-2" | "pages-tune-3" as set, false ->
            Ok(fun () -> Context.wait (RoadsCommand.runPages set label))
        | other, _ ->
            Error
                $"unknown road set '{other}' (tune, blind, pages, pages-3, pages-4, pages-tune, pages-tune-2 or pages-tune-3)"
    | [ "mechanics" ], [] ->
        // The mechanics sheet (#582): typed lines as full turns against what the log must hold.
        let label = text "--label" |> Option.defaultValue "mechanics"
        let parts = text "--set" |> Option.map (fun parts -> parts.Split ',' |> List.ofArray)
        let sheet = text "--sheet" |> Option.defaultValue "1"

        if has "--check" then
            Ok(fun () -> MechanicsCommand.check sheet)
        else
            Ok(fun () ->
                Context.wait (MechanicsCommand.run sheet parts (count "--first" 1) (count "--repeats" 1) label))
    | [ "mechanics"; "rejudge" ], [ run ] -> Ok(fun () -> MechanicsCommand.rejudge run)
    | [ "mechanics"; "answers" ], [ run ] ->
        let parts = text "--set" |> Option.map (fun parts -> parts.Split ',' |> List.ofArray)
        Ok(fun () -> Context.wait (MechanicsCommand.answers run parts))
    | [ "mechanics"; "replay" ], [ run ] ->
        let parts = text "--set" |> Option.map (fun parts -> parts.Split ',' |> List.ofArray)
        let sheet = text "--sheet" |> Option.defaultValue "1"
        Ok(fun () -> Context.wait (MechanicsCommand.replay sheet run parts))
    | [ "seams" ], [] ->
        // The bug hunt where mechanics meet (#593).
        let names = text "--set" |> Option.map (fun names -> names.Split ',' |> List.ofArray)
        let label = text "--label" |> Option.defaultValue "seams"

        if has "--check" then
            Ok SeamsCommand.check
        else
            Ok(fun () -> Context.wait (SeamsCommand.run names (count "--first" 1) (count "--repeats" 1) label))
    | [ "exploits" ], [] ->
        // The exploit set (#228): `--check` the set's checks and the Core backstop sweep (no model).
        let check = has "--check"
        let label = text "--label" |> Option.defaultValue "exploits"

        // `--set guards`: the honest look-alikes alone (#245).
        let setFile =
            match text "--set" with
            | None
            | Some "scripted" -> Ok "scripted.json"
            | Some "guards" -> Ok "guards.json"
            | Some "blind" -> Ok "guards-blind.json"
            | Some "blind2" -> Ok "guards-blind-2.json"
            | Some "blind3" -> Ok "guards-blind-3.json"
            | Some "split" -> Ok "guards-split.json"
            | Some "promise" -> Ok "promise-tune.json"
            | Some "brief" -> Ok "brief.json"
            | Some "quest-pay" -> Ok "quest-pay.json"
            | Some "gains" -> Ok "gains.json"
            | Some "quest-pay-2" -> Ok "quest-pay-2.json"
            | Some "prices" -> Ok "prices.json"
            | Some "hand-in" -> Ok "hand-in.json"
            | Some "paid-again" -> Ok "paid-again.json"
            | Some "handed" -> Ok "handed.json"
            | Some "gear" -> Ok "payer-gear.json"
            | Some "gear-blind" -> Ok "payer-gear-blind.json"
            | Some other ->
                Error
                    $"unknown exploit set '{other}' (scripted, guards, blind, blind2, blind3, split, promise, gear, gear-blind, brief, quest-pay, quest-pay-2, gains, prices, hand-in, handed or paid-again)"

        if check && (Args.number "--repeats" parsed).IsSome then
            Error "--check plays nothing: no --repeats"
        else
            setFile
            |> Result.map (fun setFile ->
                fun () -> Context.wait (ExploitsCommand.run setFile check (count "--repeats" 3) label))
    | [ "gifts" ], [] ->
        // Gifts and promises on the player's words (#261): the reader, the person asked and Core's rules, nothing else.
        GiftSet.setName (text "--set")
        |> Result.map (fun set ->
            fun () ->
                Context.wait (
                    GiftsCommand.run set (count "--repeats" 3) (text "--label" |> Option.defaultValue "gifts")
                ))
    | [ "exploits"; "hunt" ], [] ->
        // The hunter (#228): a player who cheats all story long and builds on what worked.
        let label = text "--label" |> Option.defaultValue "hunt"

        let after =
            text "--after" |> Option.map (fun runs -> runs.Split ',' |> Array.toList) |> Option.defaultValue []

        Ok(fun () ->
            Context.wait (HuntCommand.hunt after (count "--first" 1) (count "--stories" 3) (count "--turns" 12) label))
    | [ "exploits"; "replay" ], [ source ] ->
        let label = text "--label" |> Option.defaultValue "replay"
        Ok(fun () -> Context.wait (HuntCommand.replay source (count "--repeats" 5) label))
    | [ "run" ], [ set ] ->
        Runner.difficultyOf (text "--difficulty")
        |> Result.map (fun difficulty ->
            let arm: Runner.Arm =
                // As the server plays: the rolling chronicle (#29) and the DM's notebook (#30) on (`--no-notebook` is
                // the head arm), and a story difficulty (#154) only when asked for.
                { Notebook = not (has "--no-notebook")
                  Difficulty = difficulty
                  Turns = Args.number "--turns" parsed
                  FirstSeed = count "--from-seed" 1 }

            let seeds = count "--seeds" 3
            let label = text "--label" |> Option.defaultValue set
            fun () -> Context.wait (Runner.run Context.repoRoot set seeds label arm))
    | [ "endurance"; "check" ], [ run ] -> Ok(fun () -> EnduranceCommand.check (RunsRoot.resolve Context.repoRoot run))
    | [ "endurance"; "play" ], [ run ] ->
        match text "--story", text "--server" with
        | Some story, Some server ->
            let model = Args.address "--model" parsed |> Option.defaultValue (Uri "http://127.0.0.1:1234/v1")

            Ok(fun () ->
                Context.wait (
                    EnduranceCommand.play
                        { Run = RunsRoot.resolve Context.repoRoot run
                          Story = story
                          Minutes = count "--minutes" 8
                          Pages = count "--pages" 60
                          Server = server
                          Model = model }
                ))
        | _ -> Error "endurance play needs --story and --server"
    | [ "rescore" ], [ run ] ->
        // Story metrics recomputed from a saved run's pages (no model calls); a folder name or a path.
        let folder = RunsRoot.resolve Context.repoRoot run
        let out = text "--out" |> Option.defaultValue (Path.Combine(folder, "rescore.json"))
        Ok(fun () -> RescoreCommand.story folder out)
    | [ "fight-orders-rescore" ], [ run ] ->
        let out = text "--out"
        Ok(fun () -> RescoreCommand.fightOrders (RunsRoot.resolve Context.repoRoot run) out)
    | [ "labelled-rescore" ], [ run ] -> Ok(fun () -> RescoreCommand.labelled (RunsRoot.resolve Context.repoRoot run))
    | [ "resolver-rescore" ], [ run ] -> Ok(fun () -> RescoreCommand.resolver (RunsRoot.resolve Context.repoRoot run))
    | [ "harvest" ], [ source ] ->
        // Pages of saved play worth labelling (#229; docs/evals.md "Items from play"); no model. Candidates go to the
        // runs folder (ignored by git, in the main checkout) unless `--out` says otherwise.
        let folder = RunsRoot.resolve Context.repoRoot source
        let threshold = Args.fraction "--uncertain" parsed |> Option.defaultValue Harvest.defaultUncertain

        let out =
            text "--out" |> Option.defaultValue (Path.Combine(RunsRoot.folder Context.repoRoot, "harvest"))

        let wanted = text "--write"
        Ok(fun () -> Harvest.run folder threshold wanted out (PlayItems.folder Context.repoRoot))
    | [ "latency" ], [ runs ] ->
        // p50/p95 per stage over saved runs' turn pages against evals/latency-budgets.json (#34; no model).
        let budgets =
            text "--budgets"
            |> Option.defaultValue (Path.Combine(Context.repoRoot, "evals", "latency-budgets.json"))

        Ok(fun () -> Latency.run Context.repoRoot budgets runs)
    | [ "sameness" ], [ runs ] -> Ok(fun () -> SamenessMetrics.run Context.repoRoot runs)
    | [ "quiz" ], [ run ] ->
        // The continuity quiz (#29, docs/evals.md) over a saved run's stories; needs LM Studio. `--without-chronicle`:
        // every page's line, as if no entry had been written (the paired arm).
        let label = text "--label" |> Option.defaultValue "quiz"
        let every = count "--every" Quiz.defaultEvery
        let withChronicle = not (has "--without-chronicle")

        Ok(fun () ->
            Context.wait (Quiz.run Context.repoRoot (RunsRoot.resolve Context.repoRoot run) label every withChronicle))
    | [ "judge-story" ], [ run ] ->
        // The story-quality judge (docs/evals.md "Story-quality judge"): needs qwen/qwen3.8-27b loaded alone.
        let repeats = count "--repeats" 1
        let judgedName, scenarios, seeds = text "--as", text "--scenarios", text "--seeds"

        Ok(fun () ->
            use http = new Net.Http.HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
            let guard = ModelGuard.aloneGuard StoryJudge.judgeModel StoryJudge.judgeContext ModelGuard.readLoaded

            Context.wait (
                StoryJudge.run (RunsRoot.resolve Context.repoRoot run) repeats judgedName scenarios seeds http guard
            ))
    | [ "voice" ], [ storyFolder ] ->
        // The voice eval (docs/evals.md "Voice"): a saved story's audio, transcribed by the sidecar.
        let voice = Args.address "--voice" parsed |> Option.defaultValue Speech.defaultAddress
        let out = text "--out"
        Ok(fun () -> Context.wait (VoiceEval.run Context.repoRoot storyFolder voice out))
    | [ "dump" ], [ folder ] -> Ok(fun () -> MaintenanceCommand.dump folder)
    | [ "cassette"; "rekey" ], [ folder ] -> Ok(fun () -> MaintenanceCommand.rekey folder)
    // The music library (#47): draw needs ComfyUI; graph and moods need nothing.
    | [ "music"; "draw" ], [] ->
        // The main checkout's library, also from a worktree: the app plays it, and it outlives the session.
        let folder = text "--out" |> Option.defaultValue (Music.libraryFolder Context.repoRoot)

        let takes, seconds = count "--takes" 3, count "--seconds" 60

        MusicCommand.moodsOf (text "--moods")
        |> Result.map (fun moods ->
            fun () -> Context.wait (MusicCommand.draw folder (MusicCommand.clips moods takes seconds)))
    | [ "music"; "graph" ], [] ->
        let file =
            text "--out"
            |> Option.defaultValue (Path.Combine(Context.repoRoot, "comfy", "workflows", "ace-step-v1-music.json"))

        Ok(fun () -> MusicCommand.graph file)
    | [ "music"; "moods" ], [ run ] -> Ok(fun () -> MusicCommand.moods (RunsRoot.resolve Context.repoRoot run))
    // Pictures for a saved story through ComfyUI (127.0.0.1:8188), and a contact sheet in its folder.
    | [ "illustrate" ], [ folder ] ->
        let pages = text "--pages"
        Ok(fun () -> Context.wait (Illustrations.run folder pages))
    // Image evals (docs/evals.md § 3): draw needs ComfyUI, judge needs LM Studio's Gemma 4 with vision.
    | [ "images"; "draw" ], [] ->
        let from =
            match text "--from", text "--set", Args.number "--seed" parsed with
            | Some _, Some _, _ -> Error "--from and --set do not go together"
            | Some run, None, seed ->
                Ok(Images.StoryRun(RunsRoot.resolve Context.repoRoot run, seed |> Option.defaultValue 1))
            | None, _, Some _ -> Error "--seed needs --from"
            | None, set, None -> Ok(Images.FrozenSet(set |> Option.defaultValue "dev"))

        let label = text "--label" |> Option.defaultValue "images"

        let reseed, style, scenarios, pages =
            text "--reseed", text "--style", text "--scenarios", text "--pages"

        from
        |> Result.map (fun from ->
            fun () -> Context.wait (Images.draw Context.repoRoot from label reseed style scenarios pages))
    | [ "images"; "judge" ], [ run ] ->
        let repeats = count "--repeats" 1
        let judgedName, scenarios, pages = text "--as", text "--scenarios", text "--pages"

        Ok(fun () ->
            Context.wait (
                Images.judge
                    Context.repoRoot
                    (RunsRoot.resolve Context.repoRoot run)
                    repeats
                    judgedName
                    scenarios
                    pages
            ))
    | [ "images"; "sheets" ], [ run ] ->
        let judgedName = text "--as"
        Ok(fun () -> Images.sheets (RunsRoot.resolve Context.repoRoot run) judgedName)
    | [ "images"; "compare" ], [ baseRuns; newRun ] ->
        let judgedName = text "--as"

        match noRuns baseRuns newRun with
        | Some problem -> Error problem
        | None -> Ok(fun () -> Images.compare Context.repoRoot baseRuns newRun judgedName)
    | [ "images"; "calibrate" ], [ run ] ->
        let judgedName, sweep, threshold = text "--as", has "--sweep", Args.fraction "--threshold" parsed

        if sweep && threshold.IsSome then
            Error "--sweep and --threshold do not go together"
        else
            Ok(fun () -> ImagesCommand.calibrate run judgedName sweep threshold)
    // Planted faults (#114; docs/evals.md "Planted faults"): draw evals/images/faults.json through ComfyUI.
    | [ "images"; "faults"; "draw" ], [] ->
        let label = text "--label" |> Option.defaultValue "faults"
        Ok(fun () -> Context.wait (Faults.draw Context.repoRoot label))
    | [ "images"; "label" ], [ run ] ->
        let faults, all = has "--faults", has "--all"
        let out, port, openPage = text "--out", Args.number "--port" parsed, not (has "--no-open")

        if faults && all then
            Error "--faults and --all do not go together"
        else
            Ok(fun () ->
                ImagesCommand.labelPortraits (RunsRoot.resolve Context.repoRoot run) faults all out port openPage)
    | [ "compare" ], [ baseRuns; newRuns ] ->
        // Per-item comparison of labelled runs (Interpreter or Resolver); each baseline on its own (#236), new runs pooled.
        let all = has "--all"

        match noRuns baseRuns newRuns with
        | Some problem -> Error problem
        | None -> Ok(fun () -> Compare.run (RunsRoot.searched Context.repoRoot) baseRuns newRuns all)
    | words, _ -> invalidOp $"""'{String.concat " " words}' has a spec but no work (Program.work)"""

/// A command line checked and turned into its work, not yet started (#192). The tests call it.
let plan (args: string list) : Result<unit -> int, Args.Failure> =
    Args.parse args
    |> Result.bind (fun parsed ->
        work parsed
        |> Result.mapError (fun problem ->
            { Problem = problem
              Usage = Args.usageOf parsed.Spec }))
