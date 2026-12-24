/// Logs written before #329 hold money in copper, 100 to the gold. The amounts' names changed with the unit
/// (docs/design/gold-only.md section 4), so each amount tells by its own name which unit it is in: a story that went on
/// has both.
module RPGGen.Engine.CopperLogs

open System.Text.RegularExpressions

/// Each old name and the new one. No new name is an old one, so text read twice is changed once.
let names =
    Map
        [ "Gold", "Purse" // a character's
          "cp", "gold" // ChangeGold, PromiseReward, PayPromise, GoldChanged, PromisePaid
          "Cp", "Amount" // a promise, a member's share of one
          "priceCp", "price" // TendWound
          "ValueCp", "Worth" // CreateItem
          "valueCp", "worth" ] // Treasure

/// The gold a ride costs was already whole (#360), under the purse's old name: only its name changes.
let private fare =
    Regex(
        "(?<toward>\"Toward\"\\s*:\\s*\"[^\"]*\"\\s*,\\s*)\"Gold\"",
        RegexOptions.CultureInvariant ||| RegexOptions.Compiled
    )

/// An amount under an old name. Never inside a string: a quote there is escaped, so its backslash (or \u0022) stands
/// where this needs the bare quote.
let private amount =
    Regex(
        "\"(?<name>"
        + String.concat "|" names.Keys
        + ")\"(?<colon>\\s*:\\s*)(?<copper>-?\\d{1,18})(?![\\d.eE])",
        RegexOptions.CultureInvariant ||| RegexOptions.Compiled
    )

/// Copper as whole gold, rounded up: a gain of 420 is 5 and a payment of 420 is 4, so a purse never holds less than it did.
let private toGold (copper: int64) = if copper > 0L then (copper + 99L) / 100L else copper / 100L

/// JSON text with every old amount in gold, under its new name.
let read (json: string) =
    amount.Replace(
        fare.Replace(json, "${toward}\"Fare\""),
        fun found ->
            let part (group: string) = found.Groups[group].Value
            let name, copper = names[part "name"], int64 (part "copper")
            "\"" + name + "\"" + part "colon" + string (toGold copper)
    )
