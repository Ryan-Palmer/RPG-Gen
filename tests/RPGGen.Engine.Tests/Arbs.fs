module RPGGen.Engine.Tests.Arbs

open System
open FsCheck
open FsCheck.FSharp
open Expecto

/// Generators that respect our "no nulls" rule and JSON's limits (no NaN or infinities).
type Arbs =
    static member String() =
        ArbMap.defaults
        |> ArbMap.arbitrary<string>
        |> Arb.filter (fun text ->
            match box text with
            | null -> false
            | _ -> true)

    static member Float() =
        ArbMap.defaults |> ArbMap.arbitrary<float> |> Arb.filter Double.IsFinite

    static member DateTimeOffset() =
        ArbMap.defaults
        |> ArbMap.arbitrary<DateTimeOffset>
        |> Arb.filter (fun time -> time.Offset.Ticks % TimeSpan.TicksPerMinute = 0L)

let config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<Arbs> ]
        maxTest = 300 }
