/// The committed canned story (tests/fixtures/silver-compass): nine pages of a real smoke run, used by the fake
/// engine and the Playwright tests.
module RPGGen.Server.Tests.Fixture

open System.IO
open RPGGen.Engine
open RPGGen.Server

let folder = Path.Combine(Program.repoRoot, "tests", "fixtures", "silver-compass")

let story: Store.Story =
    match FakeEngine.load folder with
    | Ok story -> story
    | Error error -> failwith error
