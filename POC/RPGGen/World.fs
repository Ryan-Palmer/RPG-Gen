module World

open System.Text.Json.Serialization
open Microsoft.Extensions.AI
open System
open System.Text.Json
open System.IO

[<JsonConverter(typeof<JsonStringEnumConverter>)>]
type CharacterType =
    | PC = 0
    | NPC = 1

type Item (
    Name : string,
    Description : string)=
    [<JsonRequired>]member val Name = Name with get, set
    [<JsonRequired>]member val Description = Description with get, set

type StatusEffect (
    Description : string,
    ExpiresAt : DateTime) =
    [<JsonRequired>]member val Description = Description with get, set
    [<JsonRequired>]member val ExpiresAt = ExpiresAt with get, set

type Character (
    CharacterType : CharacterType,
    Name : string,
    Description : string,
    Status : string,
    Inventory: Item list,
    StatusEffects: StatusEffect list) =
    [<JsonRequired>]member val CharacterType = CharacterType with get, set
    [<JsonRequired>]member val Name = Name with get, set
    [<JsonRequired>]member val Description = Description with get, set
    [<JsonRequired>]member val Status = Status with get, set
    [<JsonRequired>]member val Inventory = Inventory with get, set
    [<JsonRequired>]member val StatusEffects = StatusEffects with get, set


type Location (
    Name : string,
    Items : Item list,
    Description : string) =
    [<JsonRequired>]member val Name = Name with get, set
    [<JsonRequired>]member val Items = Items with get, set
    [<JsonRequired>]member val Description = Description with get, set

type Flag (
    Description : string,
    Status : bool) =
    [<JsonRequired>]member val Description = Description with get, set
    [<JsonRequired>]member val Status = Status with get, set

type Quest (
    Name : string,
    Description : string,
    IsActive : bool) =
    [<JsonRequired>]member val Name = Name with get, set
    [<JsonRequired>]member val Description = Description with get, set
    [<JsonRequired>]member val IsActive = IsActive with get, set

type World (
    CurrentLocation : Location,
    Characters : Character list,
    Flags : Flag list,
    ActiveQuests : Quest list,
    RecentEvents : string list,
    SceneNarrative : string,
    TimeOfDay : DateTime,
    Weather : string) =
    [<JsonRequired>]member val CurrentLocation = CurrentLocation with get, set
    [<JsonRequired>]member val Characters = Characters with get, set
    [<JsonRequired>]member val Flags = Flags with get, set
    [<JsonRequired>]member val ActiveQuests = ActiveQuests with get, set
    [<JsonRequired>]member val RecentEvents = RecentEvents with get, set
    [<JsonRequired>]member val SceneNarrative = SceneNarrative with get, set
    [<JsonRequired>]member val TimeOfDay = TimeOfDay with get, set
    [<JsonRequired>]member val Weather = Weather with get, set


let mutable world = Unchecked.defaultof<World>

// Character manifest to track all characters that should persist
let mutable characterManifest : Set<string * CharacterType> = Set.empty

let addToCharacterManifest (name: string) (charType: CharacterType) =
    characterManifest <- characterManifest.Add((name, charType))
    ConsoleOutput.printWorldStateOperation $" *** Added {name} ({charType}) to character manifest ***\n"

let verifyCharacterManifest (characters: Character list) =
    let currentChars = characters |> List.map (fun c -> (c.Name, c.CharacterType)) |> Set.ofList
    let missingChars = Set.difference characterManifest currentChars
    if not (Set.isEmpty missingChars) then
        let missingList = 
            missingChars 
            |> Set.toList 
            |> List.map (fun (name, charType) -> $"{name} ({charType})")
            |> String.concat ", "
        ConsoleOutput.printWorldStateOperation $" !!! WARNING: Missing characters from manifest: {missingList} !!!\n"
        false
    else
        true

let getWorld () =
    ConsoleOutput.printWorldStateOperation " *** Loading world state ***\n"
    world

let getWorldAIFunc = AIFunctionFactory.Create((getWorld : Func<World>), "get_world", "Loads the current canonical world state. This is the source of truth for all facts about the game world. ALWAYS call this first before making any decisions.")

let setWorld (newWorld: World) =
    ConsoleOutput.printWorldStateOperation " *** Saving world state ***\n"
    
    // Verify character manifest before saving
    if not (verifyCharacterManifest newWorld.Characters) then
        ConsoleOutput.printWorldStateOperation " !!! Attempting to restore missing characters from manifest !!!\n"
        
        // Find missing characters from old world and restore them
        let currentNames = newWorld.Characters |> List.map (fun c -> c.Name) |> Set.ofList
        let missingFromOld = 
            world.Characters 
            |> List.filter (fun c -> 
                let key = (c.Name, c.CharacterType)
                characterManifest.Contains(key) && not (currentNames.Contains(c.Name)))
        
        if not (List.isEmpty missingFromOld) then
            let restoredWorld = World(
                newWorld.CurrentLocation,
                newWorld.Characters @ missingFromOld,
                newWorld.Flags,
                newWorld.ActiveQuests,
                newWorld.RecentEvents,
                newWorld.SceneNarrative,
                newWorld.TimeOfDay,
                newWorld.Weather
            )
            world <- restoredWorld
            ConsoleOutput.printWorldStateOperation $" *** Restored {missingFromOld.Length} missing characters ***\n"
        else
            world <- newWorld
    else
        world <- newWorld

let setWorldAIFunc = AIFunctionFactory.Create((setWorld : Action<World>), "set_world", "Saves the updated world state with all canonical facts.")

let removeExpiredStatusEffects () =
    ConsoleOutput.printWorldStateOperation " *** Removing expired status effects ***\n"
    let currentTime = world.TimeOfDay
    let updatedCharacters = 
        world.Characters
        |> List.map (fun character ->
            let activeEffects = 
                character.StatusEffects
                |> List.filter (fun effect -> effect.ExpiresAt > currentTime)
            Character(
                character.CharacterType,
                character.Name,
                character.Description,
                character.Status,
                character.Inventory,
                activeEffects
            )
        )
    world <- World(
        world.CurrentLocation,
        updatedCharacters,
        world.Flags,
        world.ActiveQuests,
        world.RecentEvents,
        world.SceneNarrative,
        world.TimeOfDay,
        world.Weather
    )

let pruneOldEvents maxEvents =
    if world.RecentEvents.Length > maxEvents then
        ConsoleOutput.printWorldStateOperation $" *** Pruning old events (keeping {maxEvents} most recent) ***\n"
        world <- World(
            world.CurrentLocation,
            world.Characters,
            world.Flags,
            world.ActiveQuests,
            world.RecentEvents |> List.take maxEvents,
            world.SceneNarrative,
            world.TimeOfDay,
            world.Weather
        )

let initWorldState storyThread = async {
    let factAgent = 
        Agent.getResponseAgent """
            You are a fact-extracting agent. Your job is to create a complete initial World state.
            
            CRITICAL PRESERVATION RULES (violations will cause permanent data loss):
            ???????????????????????????????????????????????????????????????
            1. CHARACTERS - Include EVERY character mentioned (player and non-player)
               - NEVER omit any character for any reason
               - Include full Name, Description, and Status for each
               - Mark player characters with CharacterType.PC (0), others with CharacterType.NPC (1)
            
            2. ITEMS - Track ALL interactable objects
               - An item is EITHER in the environment OR in a character's inventory, NEVER both
               - Include EVERY item mentioned in the story thread
            
            3. ENVIRONMENTAL DETAILS - Include in Location.Description
               - Notable features, atmosphere, exits, structures
            
            4. STORY STATE - Capture in Flags and ActiveQuests
               - Doors locked/unlocked, NPCs friendly/hostile, discovered secrets
               - Any objectives or missions mentioned
            ???????????????????????????????????????????????????????????????
            
            EXTRACTION STEPS:
            1. Read the story thread carefully, multiple times if needed
            2. Make a mental list of every character, item, and important detail
            3. Build the World object with ALL information
            4. Double-check you haven't missed any characters or significant items
            
            REQUIRED FIELDS:
            - CurrentLocation: Complete description with Name, Items, Description
            - Characters: COMPLETE list (verify count matches story)
            - Flags: Important story states
            - ActiveQuests: Any mentioned objectives
            - RecentEvents: Summary of what has happened so far (as list of strings)
            - SceneNarrative: Brief (2-3 sentences) current situation
            - TimeOfDay: Appropriate DateTime (use current date with time from context, default to noon)
            - Weather: Based on story context
            - StatusEffects: Initialize as empty lists for all characters
            
            Remember: Anything you miss is FORGOTTEN FOREVER. Be thorough and complete.
        """ [| |]
    let threadCopy = Agent.copyThread factAgent storyThread
    let! worldResponse = 
        factAgent.RunAsync<World>("""
            Extract the complete world state from this story thread.
            
            VERIFY BEFORE RETURNING:
            ? All characters mentioned are in the Characters list
            ? All items are accounted for (either in inventory or location)
            ? Location is fully described
            ? Important story states are captured in Flags
            ? RecentEvents summarizes what has happened
            
            Include all facts about: location, characters, items, quests, flags, recent events, scene narrative, time, and weather.
        """, threadCopy) |> Async.AwaitTask
    
    // Add all characters to manifest
    worldResponse.Result.Characters
    |> List.iter (fun c -> addToCharacterManifest c.Name c.CharacterType)
    
    return setWorld worldResponse.Result
}

let applyNarrative narrativeUpdate = async {
    let factAgent = 
        Agent.getResponseAgent """
            You are a world state evolution agent. You update the world state based on new story developments.
            
            WORKFLOW:
            ???????????????????????????????????????????????????????????????
            STEP 1: Call get_world to load the current canonical state
            STEP 2: Review the current state and understand what exists
            STEP 3: Read the DM's narrative response for new information
            STEP 4: Evolve the world state incrementally
            STEP 5: Verify no critical information was lost
            STEP 6: Call set_world with the evolved state
            ???????????????????????????????????????????????????????????????
            
            CRITICAL PRESERVATION RULES (violations cause permanent data loss):
            
            ?? IMMUTABLE (NEVER CHANGE):
            - Character.CharacterType (PC or NPC designation)
            - Character.Name (exact name spelling)
            - Character.Description (original character description)
            
            ? MUST PRESERVE (unless narrative explicitly contradicts):
            - ALL existing characters (especially Player Characters)
            - Character inventories and equipment
            - Location items (unless explicitly moved/consumed)
            - Quest states (unless explicitly resolved)
            - Flags (unless explicitly changed)
            - Existing StatusEffects (they are cleaned up separately - do NOT remove them)
            
            ? UPDATE BASED ON NARRATIVE:
            - Character.Status (if health/condition changes)
            - Character.Inventory (if items are picked up/dropped/used)
            - Location.Items (if items are moved/added)
            - Location.Description (if environment changes)
            - Flags (if states change)
            - ActiveQuests (if quests added/completed)
            - SceneNarrative (ALWAYS update to current situation, 2-3 sentences)
            - TimeOfDay (ALWAYS advance by realistic amount based on action duration)
            - Weather (only if narrative mentions weather change)
            
            ? ADD FROM NARRATIVE:
            - New NPCs encountered
            - New items discovered
            - New flags for new story states
            - New quests if assigned
            - New events to RecentEvents (keep list focused on recent 10-15 events)
            
            ?? SPECIAL RULES:
            - NEVER remove Player Characters (PCs). If they die, update Status to reflect death.
            - An item is EITHER in environment OR in inventory, NEVER both
            - RecentEvents should be updated with the most recent development
            - This is INCREMENTAL evolution - preserve existing state, add/update only what changed
            
            BEFORE CALLING set_world, VERIFY:
            ? All characters from get_world are still present (unless explicitly killed/removed in narrative)
            ? Player Characters are definitely still present
            ? Important items are accounted for
            ? SceneNarrative reflects current situation
            ? TimeOfDay moved forward appropriately
        """ [| getWorldAIFunc; setWorldAIFunc |]
    
    let oldCharacterCount = world.Characters.Length
    let oldPCCount = world.Characters |> List.filter (fun c -> c.CharacterType = CharacterType.PC) |> List.length
    
    do! 
        factAgent.RunAsync($"""
            STEP 1: Use get_world tool RIGHT NOW to load current state
            
            STEP 2: Note the following from current state:
            - Number of characters: {oldCharacterCount}
            - Number of Player Characters: {oldPCCount}
            - Character names: {world.Characters |> List.map (fun c -> c.Name) |> String.concat ", "}
            
            STEP 3: Read DM narrative: {narrativeUpdate}
            
            STEP 4: Evolve the world state:
            - Keep all existing characters unless narrative explicitly removes them
            - Update changed information (status, items, flags, etc.)
            - Add new information from narrative
            - Update SceneNarrative to reflect current situation
            - Advance TimeOfDay realistically (consider: conversation=1-5min, combat=1-10min, travel=30min-hours, rest=hours)
            
            STEP 5: Before calling set_world, verify:
            - All {oldCharacterCount} characters are still present (especially all {oldPCCount} Player Characters)
            - If any character is missing, ADD THEM BACK with their previous state
            - Important items are accounted for
            
            STEP 6: Use set_world tool with the complete evolved state
            
            This is incremental evolution: PRESERVE existing facts, UPDATE what changed, ADD what's new.
        """)
        |> Async.AwaitTask
        |> Async.Ignore
    
    // Verify characters weren't lost
    verifyCharacterManifest world.Characters |> ignore
}

let applyAction action actionResult = async {
    let factAgent = 
        Agent.getResponseAgent """
            You are an action-applying agent. You update the world state based on player actions and their results.
            
            WORKFLOW:
            ???????????????????????????????????????????????????????????????
            STEP 1: Call get_world to load current state
            STEP 2: Apply the action and result to update relevant fields
            STEP 3: Call set_world with the updated state
            ???????????????????????????????????????????????????????????????
            
            CRITICAL PRESERVATION RULES:
            
            ?? IMMUTABLE (NEVER CHANGE):
            - Character.CharacterType, Character.Name, Character.Description
            
            ? MUST PRESERVE:
            - ALL existing characters (especially Player Characters)
            - All existing StatusEffects (they are cleaned up separately)
            - Existing inventory items (unless explicitly dropped/used)
            - Quest states (unless action completes one)
            
            ? UPDATE BASED ON ACTION RESULT:
            - Character.Status (if health/condition affected)
            - Character.Inventory (if items picked up/dropped/used)
            - Character.StatusEffects (ADD new effects if result mentions them)
            - Location.Items (if items moved/added)
            - Flags (if action changes world states)
            - RecentEvents (ADD the action and result)
            
            ?? STATUS EFFECTS:
            - If result mentions effects (penalties, buffs, conditions), ADD them to affected character's StatusEffects
            - Calculate expiration: CurrentWorld.TimeOfDay + duration mentioned in result
            - Examples: "for 1 hour" ? +1 hour, "for 30 minutes" ? +30 minutes, "for 2 days" ? +2 days
            
            ?? SPECIAL RULES:
            - NEVER remove Player Characters
            - An item is EITHER in environment OR in inventory, NEVER both
            - ADD the action result to RecentEvents (keep list to recent 10-15 events)
            
            BEFORE CALLING set_world, VERIFY:
            ? All characters still present
            ? RecentEvents updated with this action
        """ [| getWorldAIFunc; setWorldAIFunc |]
    
    do! 
        factAgent.RunAsync($"""
            STEP 1: Use get_world tool NOW
            
            STEP 2: Player action: {action}
            Result: {actionResult}
            
            STEP 3: Update relevant fields:
            - Add to RecentEvents
            - Update character status/inventory if affected
            - Add any new status effects mentioned in result
            - Update location items if affected
            - Update flags if applicable
            
            STEP 4: Verify all characters preserved
            
            STEP 5: Use set_world tool with updated state
            
            Be thorough - missing facts are lost forever. Especially check for status effects to add.
        """)
        |> Async.AwaitTask
        |> Async.Ignore
    
    // Verify characters weren't lost
    verifyCharacterManifest world.Characters |> ignore
}

let takeAction action = async {
    let rulesAgent = 
        Agent.getResponseAgent """
            You are a rules agent for a fantasy RPG. You determine action outcomes fairly and consistently.
            
            WORKFLOW:
            ???????????????????????????????????????????????????????????????
            STEP 1: Call get_world to see the current state
            STEP 2: Evaluate the action considering all factors
            STEP 3: Decide outcome (success/failure/partial)
            STEP 4: Describe consequences clearly and concisely
            ???????????????????????????????????????????????????????????????
            
            EVALUATION FACTORS:
            - Character abilities and status
            - Active status effects (bonuses/penalties)
            - Environmental factors from location
            - Available items and equipment
            - Current flags and quest states
            - Logical physics and fantasy genre conventions
            
            OUTPUT FORMAT:
            Your response should be clear and direct:
            1. What happens (success/failure/partial)
            2. Immediate consequences
            3. Any status effects applied (with duration)
            
            Keep it concise - this is for game rules, not narrative embellishment.
            The DM will handle the storytelling.
            
            STATUS EFFECTS:
            - Apply when appropriate (injuries, buffs, debuffs, conditions)
            - ALWAYS specify duration explicitly (e.g., "for 1 hour", "for 30 minutes", "until rested")
            - Consider existing effects when evaluating actions
            - Examples: "-1 to perception for 2 hours", "poisoned for 4 hours", "blessed for 10 minutes"
            
            Be fair but challenging. Not all actions succeed, but be consistent with world state.
        """ [| getWorldAIFunc |]

    let! actionResponse = 
        rulesAgent.RunAsync($"""
            STEP 1: Use get_world tool NOW to load current state
            
            STEP 2: Evaluate this action: {action}
            
            Consider:
            - Character status and active status effects
            - Available equipment and items
            - Environmental factors
            - Logical consequences
            
            STEP 3: Describe outcome clearly:
            - What happens (success/failure/partial)
            - Consequences
            - Any new status effects with specific durations
            
            Be concise and clear. The DM will embellish the narrative.
        """) |> Async.AwaitTask

    return actionResponse.Text
}