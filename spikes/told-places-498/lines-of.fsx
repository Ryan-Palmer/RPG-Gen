#load "load.fsx"
open System
open System.IO
open System.Text
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
/// #498 step 1: what the story holds that somebody could have told of the place they go to, at most 12, newest last.
type Line = { Page: int; Text: string }
type Case =
    { Id: string; Kind: string; Story: string; Page: int; Here: string; Input: string; Lines: string list }
let sha (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("498 " + text)))
let most = 12
/// Of the pages before the one about to be written, without the last: people's own lines, lore and facts.
let linesOf (pages: Page list) (input: string) =
    let world = Evolve.ofPages pages
    let seen = PlayersView.seen pages input world
    let last = (List.last pages).Number
    [ for page in pages do
        if page.Number < last then
            for m in Regex.Matches(page.Beat, "([^.!?“”]+?) says: “([^”]+)”") do
                { Page = page.Number; Text = $"{m.Groups[1].Value.Trim()} said: \"{m.Groups[2].Value}\"" }
            for event in page.Events do
                match event with
                | LoreAdded text when List.contains text world.Lore -> { Page = page.Number; Text = text }
                | FactSet(key, value) when world.Facts.TryFind key = Some value -> { Page = page.Number; Text = value }
                | _ -> () ]
    |> List.distinctBy _.Text
    |> List.filter (fun line -> not (PlayersView.namesHidden seen line.Text))
    |> fun lines -> lines |> List.skip (max 0 (lines.Length - most))
let caseAt id kind story (pages: Page list) number input =
    let before = pages |> List.filter (fun page -> page.Number < number)
    let world = Evolve.ofPages before
    { Id = id; Kind = kind; Story = story; Page = number; Input = input
      Here = world.Locations[world.PartyLocation].Name
      Lines = linesOf before input |> List.map _.Text }
