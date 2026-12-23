/// The options panel (#298, docs/design/options-panel.md): up to three suggested actions of different kinds, each read by
/// the game's own Interpreter and tried by its rules before it is shown. Not in play: only the evals call it.
module RPGGen.Engine.OptionStep

open System.Diagnostics
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

/// How many options the panel shows, beside "Something else".
let shown = 3

/// What a page can offer: the heroes who can act, what a move can be about (id and name), and each kind with its ids.
type Offer =
    { Members: string list
      Named: (string * string) list
      Kinds: (string * string list) list }

/// The offer after a page, from the players' view (`PlayersView.world`). A kind with nothing to be about is left out.
let offer (players: World) : Offer =
    let characters, items, _ = Ask.visible players
    let here = players.Locations[players.PartyLocation]
    let person (id: CharacterId) = Id.character id, players.Characters[id].Name
    let party, others = characters |> List.partition (fun id -> List.contains id players.Party)
    let talkers = Asked.company players |> List.map (_.Id >> person)
    let things = items |> List.map (fun id -> Id.item id, players.Items[id].Name)
    let place = Id.location here.Id, here.Name

    let ways =
        Commands.exits players
        |> List.map (fun exit -> Id.location exit.To, $"{exit.Label}, to {players.Locations[exit.To].Name}")
        |> List.distinctBy fst

    let around = place :: (others |> List.map person) @ things
    let everything = List.distinctBy fst (around @ ways)

    { Members = party |> List.filter (fun id -> Sheet.canAct players.Characters[id]) |> List.map Id.character
      Named = everything
      Kinds =
        [ "Talk", talkers; "Search", around; "Act", around; "Go", ways; "Surprise", everything ]
        |> List.map (fun (kind, about) -> kind, List.map fst about)
        |> List.filter (fun (_, about) -> not about.IsEmpty) }

/// One written move of a kind.
type Move =
    { Kind: string
      Who: string
      About: string
      Words: string }

/// Why a move would not be shown; None when it can be.
type Checked =
    {
        Move: Move
        /// The odds the ranking question gave it, the mean of both orders.
        Odds: float
        /// The planned actions the Interpreter read, which a click could play as they are.
        Actions: PlannedAction list
        Problem: string option
    }

type Panel =
    {
        Written: Move list
        /// The moves in the order they were tried: the first `shown` without a problem are the panel.
        Tried: Checked list
        /// Seconds for the writing, the ranking and the checks.
        WriteSeconds: float
        RankSeconds: float
        CheckSeconds: float
    }

    member panel.Options = panel.Tried |> List.filter _.Problem.IsNone

let private movesOf (reply: Schema.OptionMoves) =
    [ "Talk", reply.Talk
      "Search", reply.Search
      "Act", reply.Act
      "Go", reply.Go
      "Surprise", reply.Surprise ]
    |> List.choose (fun (kind, move) ->
        move
        |> Option.map (fun move ->
            { Kind = kind
              Who = move.Who
              About = move.About
              Words = TablePrompts.tidyMove move.Words }))

/// Why the game would refuse these actions: one it calls impossible, one the rules refuse when it is tried, or nothing
/// for a hero to do. `rng`: the dice the next page would roll (a refusal does not hang on them).
let refusal (difficulty: StoryDifficulty option) (rng: Rng) (world: World) (actions: PlannedAction list) =
    let impossible =
        actions
        |> List.tryPick (fun action ->
            match action.Kind with
            | Impossible reason -> Some reason
            | _ -> None)

    let refused () =
        (Mechanics.runWith difficulty rng world actions).Rolls
        |> List.tryPick (function
            | Refused(_, reason) -> Some reason
            | _ -> None)

    if actions.IsEmpty then Some "nothing to do" else impossible |> Option.orElseWith refused

/// The ranking question's letters.
let private letters = [ "A"; "B"; "C"; "D"; "E" ]

/// Each move with its mean odds over the list as written and reversed, the likeliest first.
let private rank (engine: Engine) (known: string) (moves: Move list) ct =
    task {
        let! orders =
            [ moves; List.rev moves ]
            |> inOrder (fun order ->
                task {
                    let lettered = List.zip (List.truncate order.Length letters) order

                    let! odds, _ =
                        askOdds
                            engine
                            "optionrank"
                            OptionPrompts.rankRule
                            (OptionPrompts.rankQuestion
                                known
                                (lettered |> List.map (fun (letter, move) -> letter, move.Words)))
                            (List.map fst lettered)
                            ct

                    return
                        lettered
                        |> List.map (fun (letter, move) ->
                            move.Kind, odds |> Option.bind (Map.tryFind letter) |> Option.defaultValue 0.0)
                        |> Map.ofList
                })

        return
            moves
            |> List.map (fun move -> move, orders |> List.averageBy (fun odds -> odds[move.Kind]))
            |> List.sortByDescending snd
    }

/// The ranked moves with each one about something no earlier move is about first, then the repeats, both in rank order.
let varied (ranked: (Move * float) list) =
    let first = ranked |> List.distinctBy (fun (move, _) -> move.About)
    first @ (ranked |> List.except first)

/// Tries the ranked moves in turn until `shown` of them stand; the rest are not tried.
let private tryUntilFull check (ranked: (Move * float) list) =
    ranked
    |> TaskSeq.ofList
    |> TaskSeq.foldAsync
        (fun (tried: Checked list) next ->
            task {
                if (tried |> List.filter _.Problem.IsNone |> List.length) >= shown then
                    return tried
                else
                    let! result = check next
                    return tried @ [ result ]
            })
        []

/// The writer, as the suggester (#43): the same temperature, its own instructions.
let private writer (engine: Engine) =
    Llm.agent (Llm.chatClient engine.Http engine.Settings) "optionwriter" OptionPrompts.writer 0.9f

/// The panel after the last of `pages`. `known`: what the players know (Server's `Suggest.known`).
let panel (engine: Engine) (header: StoryHeader) (pages: Page list) (known: string) (ct: CancellationToken) =
    task {
        let world = Evolve.ofPages pages
        let view = Interpret.view world pages
        let offer = offer (PlayersView.world pages world)

        let! reply, writeCall =
            tryJson<Schema.OptionMoves>
                (writer engine)
                "options"
                (Schema.optionMoves offer.Members offer.Kinds)
                (OptionPrompts.writeUser known offer.Named (List.map fst offer.Kinds))
                ct

        match reply with
        | Error error -> return Error error
        | Ok reply ->
            let written = movesOf reply
            let ranking = Stopwatch.StartNew()
            let! ranked = rank engine known written ct
            let rankSeconds = ranking.Elapsed.TotalSeconds

            let check (move: Move, odds: float) =
                task {
                    let! read, _, _ = Interpret.interpret engine world view move.Words ct
                    let actions = read |> Result.map fst |> Result.defaultValue []

                    let problem = refusal header.Difficulty (Rng.forPageMixed header.Seed pages.Length) world actions

                    return
                        { Move = move
                          Odds = odds
                          Actions = actions
                          Problem = problem }
                }

            let checking = Stopwatch.StartNew()
            let! tried = tryUntilFull check (varied ranked)

            return
                Ok
                    { Written = written
                      Tried = tried
                      WriteSeconds = writeCall.Seconds
                      RankSeconds = rankSeconds
                      CheckSeconds = checking.Elapsed.TotalSeconds }
    }
