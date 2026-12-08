namespace RPGGen.Core

/// Dice expressions such as 2d6+1. Rolling goes through an Rng so stories replay.
type Dice = { Count: int; Sides: int; Bonus: int }

module Dice =
    let d count sides = { Count = count; Sides = sides; Bonus = 0 }
    let plus bonus dice = { dice with Bonus = dice.Bonus + bonus }

    let format dice =
        let bonus =
            if dice.Bonus > 0 then $"+{dice.Bonus}"
            elif dice.Bonus < 0 then string dice.Bonus
            else ""

        $"{dice.Count}d{dice.Sides}{bonus}"

    let tryParse (text: string) =
        let parsed =
            System.Text.RegularExpressions.Regex.Match(text.Replace(" ", ""), @"^(\d*)d(\d+)([+-]\d+)?$")

        if not parsed.Success then
            None
        else
            let count = if parsed.Groups[1].Value = "" then 1 else int parsed.Groups[1].Value
            let bonus = if parsed.Groups[3].Success then int parsed.Groups[3].Value else 0
            Some { Count = count; Sides = int parsed.Groups[2].Value; Bonus = bonus }

/// Deterministic random numbers. A story's Rng for page n is seeded from (story seed, n),
/// so a page re-run gives the same rolls and the log never needs re-rolling (events store results).
type Rng = { Next: int -> int } // Next sides -> 1..sides

module Rng =
    /// SplitMix64: small, fast, and identical on every platform (System.Random's algorithm is not a contract).
    /// The one deliberate piece of mutable state in Core: the generator's counter, hidden behind `Next`, so the rules
    /// can take an `Rng` instead of threading generator state through every function.
    let seeded (seed: uint64) =
        let mutable state = seed

        let next () =
            state <- state + 0x9E3779B97F4A7C15UL
            let mixed = (state ^^^ (state >>> 30)) * 0xBF58476D1CE4E5B9UL
            let mixed = (mixed ^^^ (mixed >>> 27)) * 0x94D049BB133111EBUL
            mixed ^^^ (mixed >>> 31)

        { Next = fun sides -> int (next () % uint64 sides) + 1 }

    /// Seed for one page of one story.
    let forPage (storySeed: uint64) (page: int) =
        seeded (storySeed ^^^ (uint64 page * 0x9E3779B97F4A7C15UL))

    /// A fixed sequence, for tests: returns the values in order, cycling.
    let fixedRolls (values: int list) =
        let rolls = List.toArray values
        let mutable index = -1

        { Next =
            fun _ ->
                index <- index + 1
                rolls[index % rolls.Length] }

    let roll (rng: Rng) (dice: Dice) =
        let faces = List.init dice.Count (fun _ -> rng.Next dice.Sides)
        faces, List.sum faces + dice.Bonus
