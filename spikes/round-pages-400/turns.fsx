// #400: the turns of a round page in which someone rolled no attack, for noblow.fsx and unseen.fsx.
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine

/// The round pages the run played itself, each with the world before and after it: the last fight's, from its first round.
let played (pages: Page list) =
    let rounds =
        pages
        |> List.scan (fun (_, world, _) page -> world, Evolve.fold world (Evolve.pageEvents page), Some page) (Evolve.empty, Evolve.empty, None)
        |> List.choose (fun (before, after, page) ->
            page |> Option.filter _.Round.IsSome |> Option.map (fun page -> before, page, after))

    let first = rounds |> List.tryFindIndexBack (fun (_, page, _) -> page.Round = Some 1) |> Option.defaultValue 0
    List.skip (min first rounds.Length) rounds

type Turn = { Who: CharacterId; Kind: string; Told: string }

/// The turns of a page in which nobody rolled an attack or cast to harm. Someone who was down already, or who fell or was
/// killed with no die of their own, had no turn. A foe that had given up has none either.
let turns (before: World, page: Page, after: World) =
    let combat = before.Combat |> Option.orElse after.Combat

    let own who =
        page.Rolls
        |> List.filter (function
            | Checked(actor, SavingThrow _, _, _, _) -> false
            | Checked(actor, _, _, _, _)
            | Contested(actor, _, _, _, _)
            | Refused(actor, _)
            | Skipped(actor, _)
            | Closed(actor, _, _)
            | Unrolled actor -> actor = who
            | _ -> false)

    let attacked who =
        page.Rolls
        |> List.exists (function
            | Attacked(actor, _, _, _, _, _, _, _) -> actor = who
            | _ -> false)

    let harmful who =
        page.Actions
        |> List.exists (fun act ->
            act.Actor = who
            && match act.Kind with
               | Breathe _ -> true
               | Cast(_, targets) -> targets |> List.exists (fun target -> not (List.contains target before.Party))
               | _ -> false)

    combat
    |> Option.map _.Order
    |> Option.defaultValue []
    |> List.map _.Id
    |> List.filter (fun who ->
        let stood = before.Characters.TryFind who |> Option.forall (fun one -> one.Life = Alive)
        let fell = after.Characters.TryFind who |> Option.exists (fun one -> one.Life <> Alive)
        let hostile = List.contains who before.Party || (before.Characters.TryFind who |> Option.forall (fun one -> one.Attitude = Hostile))
        stood && hostile && not (attacked who) && not (harmful who) && not (fell && (own who).IsEmpty))
    |> List.map (fun who ->
        let rolls = own who
        let orders = page.Actions |> List.filter (fun act -> act.Actor = who)

        let kind =
            if rolls |> List.exists (function Refused _ -> true | _ -> false) then "refused"
            elif rolls |> List.exists _.IsSkipped then "no foe left"
            elif rolls |> List.exists _.IsClosed then "moved in"
            elif rolls |> List.exists _.IsContested then
                if rolls |> List.exists (function Contested(_, _, _, _, true) -> true | _ -> false) then "contest won" else "contest lost"
            elif rolls |> List.exists _.IsChecked then
                if rolls |> List.exists (function Checked(_, _, _, _, true) -> true | _ -> false) then "check won" else "check lost"
            elif page.Events |> List.exists (function CombatantLeft(one, _) -> one = who | _ -> false) then "left"
            elif orders |> List.exists (fun act -> match act.Kind with Cast _ | UseFeature _ -> true | _ -> false) then "spell or feature"
            else "waited or guarded"

        let result =
            match kind with
            | "check won" | "contest won" -> "the dice: it WORKS"
            | "check lost" | "contest lost" -> "the dice: it FAILS"
            | "refused" -> "code refused it: it does not happen"
            | other -> other

        let words = orders |> List.map _.Intent |> String.concat " / "
        { Who = who; Kind = kind; Told = $"{after.Characters[who].Name}: {words} ({result})" })
