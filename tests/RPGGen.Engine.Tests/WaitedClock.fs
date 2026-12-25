/// Time for tests of code that waits.
[<AutoOpen>]
module RPGGen.Engine.Tests.WaitedClock

open System
open System.Threading
open System.Threading.Tasks

/// A clock that moves only when it is waited on, and then at once: a busy PC takes no time from the limit (#512). A deadline set as a
/// timer on it would be over at once: give it only to code that waits by `Task.Delay` and reads the time.
type WaitedClock() =
    inherit TimeProvider()
    let mutable now = 0L // a test fake's state, in ticks

    override _.TimestampFrequency = TimeSpan.TicksPerSecond
    override _.GetTimestamp() = now

    override _.CreateTimer(callback, state, due, _) =
        now <- now + due.Ticks
        callback.Invoke state

        { new ITimer with
            member _.Change(_, _) = true
          interface IDisposable with
              member _.Dispose() = ()
          interface IAsyncDisposable with
              member _.DisposeAsync() = ValueTask.CompletedTask }
