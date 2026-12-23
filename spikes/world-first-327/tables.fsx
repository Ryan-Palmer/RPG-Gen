// #327 run 1: the short roll's tables, frozen before the run. Written without an eye to the six worlds. Threats and stakes are the
// app's (Sequel.threats, Sequel.stakes). Names are two parts, clumsy parts struck out by hand; no name word is a sample hero's.
module Tables

open System
open RPGGen.Core

type Person = { Name: string; Pronouns: string; Trade: string }
/// The first of `People` owns the plan in every act; the second helps them with it or stands in their way (after run 1).
type Roll = { Threat: string; Stake: string; People: Person list; Helps: bool }

let starts = "Al Bar Bel Bre Cor Dag Dor Ed El Gar Gis Had Hel Ib Jor Kes Lor Mar Mel Nor Od Os Per Quil Ros Sab Tam Tor Ul Var Wen Yor Zel".Split ' '
let ends = "a ard as bert da den dis dra eth fred gar go ic iel ka la lin lo mar mund na nor o ra ric ro sa sten ta tha vin wen win wyn".Split ' '
/// Real words, a common name of one sex only, or a part said twice; struck out by hand.
let clumsy = set ("Alas Ala Bara Barda Barlin Bella Belra Breda Corra Dora Dorin Eda Elda Ella Elo Elra Hela Hello Iba Kesa Lora Lorin Marda Maric Marlin Marna Marta Mella Nora Norna Norden Norra Osas Oda Persa Rosa Rosden Sabra Tamra Tora Torda Ulo Wenwen Wenwin Zelo Zelda Hadar Hadas Gara Garda Garric Eldas Alda Alden Aldra Alric Alra Marra".Split ' ')
let trades =
    "innkeeper;smith;miller;beekeeper;midwife;gravedigger;carter;baker;map maker;tax clerk;glassblower;weaver;dyer;tanner;fletcher;shepherd;horse trader;bone setter;apothecary;scribe;judge;bailiff;soldier;deserter;guard sergeant;hunter;trapper;fisher;rope maker;bell founder;lamp lighter;singer;puppeteer;cook;brewer;candle maker;locksmith;pawnbroker;rat catcher;well digger;mason;carpenter;herbalist;hermit;pilgrim;teacher;toll keeper;messenger;clock maker;book binder".Split ';'
let pronouns = [| "she"; "she"; "she"; "she"; "he"; "he"; "he"; "he"; "they" |]

/// A seed that does not change between runs of .NET (String.GetHashCode does).
let seedOf (id: string) = id |> Seq.fold (fun total letter -> (total * 31 + int letter) % 1_000_003) 327

let roll (id: string) (repeat: int) : Roll =
    let order = Random(seedOf id)
    let threats, stakes = List.toArray Sequel.threats, List.toArray Sequel.stakes
    order.Shuffle threats
    order.Shuffle stakes
    let rng = Random(seedOf id * 100 + repeat)
    let names = [| for first in starts do for last in ends do if not (clumsy.Contains(first + last)) then first + last |]
    let work = Array.copy trades
    rng.Shuffle names
    rng.Shuffle work
    let people = [ for index in 0..5 -> { Name = names[index]; Pronouns = pronouns[rng.Next pronouns.Length]; Trade = work[index] } ]
    // Drawn last, so the threats, stakes and people are run 1's.
    { Threat = threats[(repeat - 1) % threats.Length]
      Stake = stakes[(repeat - 1) % stakes.Length]
      People = people
      Helps = rng.Next 2 = 0 }
