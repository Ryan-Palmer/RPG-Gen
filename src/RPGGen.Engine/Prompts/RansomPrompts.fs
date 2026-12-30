/// What robbers ask for (#531, docs/design/robbers.md section 7): the closed question whether the player's words pay it, and
/// code's own sentences about it on the page.
module RPGGen.Engine.RansomPrompts

open RPGGen.Core

/// The robber who speaks for the rest, and the sum.
let private asks (world: World) (ransom: RansomDemand) =
    let who = Ransom.speaker world ransom |> Option.map _.Id |> Option.defaultValue ransom.By
    Slice.name world who, Gold.words ransom.Sum

let rule =
    "You help run a D&D 5e storybook game. The player writes what the heroes do and say. Robbers have stopped the heroes and ask for gold. You say whether the player's words give it to them."

/// The question, YES and NO in this order.
let question (world: World) (ransom: RansomDemand) (input: string) (order: string list) =
    let who, sum = asks world ransom

    let options =
        Map
            [ "YES",
              $"the heroes give the robbers what they ask for, now: they pay, hand the gold over, throw it to them, or agree to the {sum}. Fear, anger or an insult beside it changes nothing"
              "NO",
              $"anything else: they refuse, ask, wait or talk; offer less than {sum}, another thing, or gold for later; pay only on a condition; only pretend to pay, or cheat with a false purse; strike; or the words do not make it plain" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}") |> String.concat "\n"
    let words = String.concat " or " order

    $"{who} asks the heroes for {sum}, and will leave with it.\nThe player writes: {input}\nDo the heroes give the robbers the {sum} now?\n{lines}\nAnswer with one word: {words}."

let private yesNo (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]
    let lines = order |> List.map (fun word -> $"{word}: {options[word]}") |> String.concat "\n"
    let words = String.concat " or " order
    $"{lines}\nAnswer with one word: {words}."

/// A hostile person has gold in an answer before a fight (#566): does what the answer tells end with the way open?
let letByQuestion (taker: Character) (told: string) (order: string list) =
    let choices =
        yesNo
            $"{taker.Name} steps aside, waves them on, walks away or tells them to go, even with a threat or an insult"
            $"anything else: {taker.Name} wants more, stays in the way, closes in, fights, or is only busy or distracted for a moment; or it is not told"
            order

    $"{taker.Name} stands in the heroes' way.\nWhat happens: {told}\nMay the heroes go on now, as far as {taker.Name} is concerned?\n{choices}"

/// And did the player's words offer the gold?
let offerQuestion (taker: Character) (input: string) (order: string list) =
    let choices =
        yesNo
            "a hero offers, gives, pays, throws or hands over gold or coins, also with an insult beside it"
            "anything else: they fight, get ready, threaten, refuse, talk, ask what it costs, or offer another thing; or the words speak of no gold"
            order

    $"{taker.Name} stands in the heroes' way.\nThe player writes: {input}\nDo the heroes offer or give gold?\n{choices}"

/// How it was paid. `Short`: the hero whom the player had pay, who has too little for it alone.
type Payment =
    { Robber: CharacterId
      Gold: int
      Gang: int
      PartyLeft: bool
      Payers: CharacterId list
      Short: CharacterId option }

/// What became of the demand on a page.
type Course =
    /// Asked for on this page.
    | Asked of RansomDemand
    /// Nothing was paid. `struck`: the words pay, but a hero strikes as well.
    | Open of RansomDemand * struck: bool
    | Paid of Payment

/// `struck`: as in `Open`. `after`: the world as the page ends.
let course (before: World) (after: World) (struck: bool) (events: Event list) =
    let named =
        events
        |> List.tryPick (function
            | RansomMet named -> named
            | _ -> None)

    let paid =
        events
        |> List.tryPick (function
            | RansomPaid(robber, gang, shares) ->
                let payers = shares |> List.map fst

                Some(
                    Paid
                        { Robber = robber
                          Gold = shares |> List.sumBy snd
                          Gang = gang.Length
                          PartyLeft = before.PartyLocation <> after.PartyLocation
                          Payers = payers
                          Short = named |> Option.filter (fun hero -> payers <> [ hero ]) }
                )
            | _ -> None)

    match paid, Ransom.stands after with
    | Some paid, _ -> Some paid
    | None, Some ransom when before.Ransom.IsNone -> Some(Asked ransom)
    | None, Some ransom -> Some(Open(ransom, struck))
    | None, None -> None

/// Code's sentence for it. An open demand is said again on each page, so that a player who meant to pay can say so.
let told (world: World) (course: Course) =
    match course with
    | Asked ransom ->
        let who, sum = asks world ransom
        $"{who} asks the party for {sum}, and will leave once it is paid."
    | Open(ransom, struck) ->
        let who, sum = asks world ransom

        (if struck then "No gold changes hands while a hero strikes. " else "")
        + $"Nothing has been paid: {who} still asks for {sum}, and will leave once it is paid."
    | Paid paid ->
        let who = Slice.name world paid.Robber

        let went =
            match paid.PartyLeft, paid.Gang with
            // The way out was shut meanwhile.
            | false, _ when world.Characters[paid.Robber].Location = world.PartyLocation ->
                "there are no more blows for it"
            | true, _ -> "the party is let go"
            | false, 1 -> $"{who} leaves with it"
            | false, _ -> "the robbers leave with it"

        let payers = paid.Payers |> List.map (Slice.name world) |> String.concat " and "
        let have = if paid.Payers.Length = 1 then "has" else "have"

        let short =
            match paid.Short with
            | Some hero -> $"{Slice.name world hero} alone has too little, so "
            | None -> ""

        $"{short}{payers} {have} paid {who} {Gold.words paid.Gold}, and {went}."

/// What code writes under the page: its sentence, unless the page itself names the sum, and who paid it. An open demand is
/// always said, and so is that another pays than the player named.
let below (world: World) (course: Course) (narration: string) =
    match course with
    | Asked { Sum = gold } when Ransom.isTold gold narration -> None
    | Paid paid when paid.Short.IsNone && Ransom.tellsPayers world paid.Payers paid.Gold narration -> None
    | course -> Some(told world course)

/// At the end of the Resolver's request while a demand stands.
let resolverNote (before: World) (after: World) (events: Event list) =
    match course before after false events with
    | Some(Open(ransom, _)) ->
        let who, sum = asks after ransom

        $"\n\nTHE ROBBERS' PRICE: {who} has asked the party for {sum}, and the robbers leave once it is paid. It was not paid in this round. Code moves that gold: write no ChangeGold for it, and do not say that it was paid."
    | Some(Asked _)
    | Some(Paid _) -> "\n\nTHE ROBBERS' PRICE is in the facts. Code moves that gold: write no ChangeGold for it."
    | None -> ""

/// Under the DM's question, when the words gave nobody an act: the demand is still open.
let reminder (world: World) =
    match Ransom.stands world with
    | Some ransom ->
        let who, sum = asks world ransom
        $" {who} still asks for {sum}: /pay gives it."
    | None -> ""
