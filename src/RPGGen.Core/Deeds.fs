/// A deed at the story's great moment (docs/design/deed-turns.md): the act that a turning point waits for. Pure.
module RPGGen.Core.Deeds

let words = [ "YES"; "NO" ]

/// How sure both option orders must be. A deed missed can be done again on the next page; a book closed by a small act cannot
/// be opened again.
let sure = 0.8

let isDeed (odds: Map<string, float> option list) = Odds.allAtLeast sure words "YES" odds
