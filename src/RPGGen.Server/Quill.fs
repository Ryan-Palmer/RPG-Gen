/// The quill's slash commands (#89): what each command can name right now, for autocomplete (part B draws it).
module RPGGen.Server.Quill

open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// GET /api/stories/{id}/commands: the verbs and their arguments' choices from the players' view of the world
/// (Commands.completions: exits from here but never hidden ones, live items, people present, the party, skills).
let commands (stories: Store.StoriesRoot) (id: string) : HttpHandler =
    fun next ctx ->
        match Store.load stories id with
        | Ok story when not story.Pages.IsEmpty -> json (Commands.completions story.World) next ctx
        | Ok _ -> problem 404 $"story '{id}' has no opening page (its opening failed)" next ctx
        | Error error -> problem 404 error next ctx
