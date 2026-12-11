namespace RPGGen.Core

open RPGGen.Core.Srd

// Foe AI in code (#100; Ryan, 10 Dec, in #130: game AI, not a model call). The pure parts: a foe's target weights by
// temperament, the weighted seeded pick, and the morale rule. `Combat` gathers the inputs and plays the results.
// Consistent and fair, not predictable: the same situation and dice give the same choice; another page's dice may not.

/// A party member a foe could strike, as the foe sees it this round.
type Candidate =
    {
        Id: CharacterId
        /// Down and dying: offered only to a Cruel foe (#107), and only while someone else still stands.
        Down: bool
        /// The standing member with the lowest current HP (ties: the earlier in the initiative order).
        Weakest: bool
        /// This member attacked the foe last round.
        StruckMe: bool
        /// Code's plain pick (#118): the standing member fewest foes go for this round.
        Spread: bool
    }

/// What a foe does when its morale breaks.
type Broken =
    | Flees of toward: LocationId
    | Yields
    /// It fails the save but cannot or will not leave (a beast with no way out).
    | FightsOn

[<RequireQualifiedAccess>]
module Tactics =

    /// One choice by weight: an option of weight w out of a total T is picked w times in T. Weight 0 is never picked.
    /// One option, or none: no draw, so a foe with no real choice moves no die.
    let pick (rng: Rng) (options: (int * 'T) list) : 'T option =
        match options |> List.filter (fun (weight, _) -> weight > 0) with
        | [] -> None
        | [ _, only ] -> Some only
        | weighted ->
            let roll = rng.Next(List.sumBy fst weighted)

            weighted
            |> List.scan (fun (total, _) (weight, option) -> total + weight, Some option) (0, None)
            |> List.tryPick (fun (total, option) -> if total >= roll then option else None)

    /// How much a foe of this temperament wants to strike this member (0: never).
    /// Mindless: whoever struck it 3, anyone else 1. Pack (one pick for the whole pack) and Cruel: the weakest 3,
    /// anyone else 1; Cruel also a downed member 1. Cowardly: whoever struck it 1, the weakest 4, anyone else 2.
    /// Disciplined: code's spread pick 3, anyone else 1.
    let weight (temperament: Temperament) (candidate: Candidate) =
        match temperament, candidate with
        | Cruel, { Down = true } -> 1
        | _, { Down = true } -> 0
        | Mindless, { StruckMe = true } -> 3
        | Mindless, _ -> 1
        | (Pack | Cruel), { Weakest = true } -> 3
        | (Pack | Cruel), _ -> 1
        | Cowardly, { StruckMe = true } -> 1
        | Cowardly, { Weakest = true } -> 4
        | Cowardly, _ -> 2
        | Disciplined, { Spread = true } -> 3
        | Disciplined, _ -> 1

    /// A foe's target: a weighted pick among the candidates (`weight`).
    let target (rng: Rng) (temperament: Temperament) (candidates: Candidate list) =
        candidates |> List.map (fun candidate -> weight temperament candidate, candidate.Id) |> pick rng

    // ---------- morale ----------

    /// The morale save: Wisdom, DC 10 (the DMG's optional morale rule; not in SRD 5.2.1).
    let moraleDc = 10

    /// The share of its HP Max (numerator, denominator) at or below which a foe is bloodied and checks morale, by the
    /// story's difficulty (#154): Gentle 3/4 (foes break sooner), Hard 1/4 (later), Normal and a story without a
    /// difficulty 1/2 (the rule before #154). The DC and the leader trigger stay as they are.
    let bloodiedAt (difficulty: StoryDifficulty option) =
        match difficulty with
        | Some StoryDifficulty.Gentle -> 3, 4
        | Some StoryDifficulty.Hard -> 1, 4
        | Some StoryDifficulty.Normal
        | None -> 1, 2

    /// Whether a foe's HP crossed the share (`bloodiedAt`) this round: above it before (`was`), at or below it now.
    /// An edge, so a foe already at or below it when the round began is not asked again.
    let crossed (numerator: int, denominator: int) (max: int) (was: int) (now: int) =
        was * denominator > max * numerator && now * denominator <= max * numerator

    /// Whether a foe makes a morale save this round. The triggers happen once each: it dropped to half its HP or
    /// fewer this round (`bloodied`), or its leader fell this round (`leaderFell`). Mindless foes never check;
    /// Disciplined ones only when their leader falls.
    let checksMorale (temperament: Temperament) (bloodied: bool) (leaderFell: bool) =
        match temperament with
        | Mindless -> false
        | Disciplined -> leaderFell
        | Pack
        | Cowardly
        | Cruel -> bloodied || leaderFell

    /// What a foe whose morale broke does. Pack and Cruel run if there is a way out, else fight on. Cowardly: in
    /// reach of the party (`close`) it yields 2 times in 3 and runs otherwise; out of reach it runs; with no way out it
    /// yields. Disciplined: yields. The only draw is the Cowardly foe's choice in reach with a way out.
    let broken (rng: Rng) (temperament: Temperament) (close: bool) (wayOut: LocationId option) =
        match temperament, wayOut with
        | (Pack | Cruel | Mindless), Some toward -> Flees toward
        | (Pack | Cruel | Mindless), None -> FightsOn
        | Disciplined, _ -> Yields
        | Cowardly, None -> Yields
        | Cowardly, Some toward when close -> pick rng [ 2, Yields; 1, Flees toward ] |> Option.defaultValue Yields
        | Cowardly, Some toward -> Flees toward
