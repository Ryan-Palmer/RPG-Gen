# RPG Generator - AI Consistency Improvements

## Summary of Changes

This document outlines the improvements made to prevent AI agents from forgetting or removing important details (especially characters) from the game world.

## Problems Identified

1. **Character Loss**: AI agents occasionally omit characters when updating world state
2. **Context Dilution**: Fresh thread creation each turn loses conversational context
3. **No Validation**: No mechanism to detect when critical information is lost
4. **Vague Preservation Rules**: Prompt instructions about preservation weren't explicit enough

## Solutions Implemented

### 1. Character Manifest System (NEW)

**File**: `World.fs`

Added a persistent character registry that tracks all characters ever introduced:

```fsharp
let mutable characterManifest : Set<string * CharacterType> = Set.empty
```

- **`addToCharacterManifest`**: Registers characters when they first appear
- **`verifyCharacterManifest`**: Checks if all registered characters are still present
- **Automatic Restoration**: If characters are missing, they're restored from previous world state

**Benefits**:
- Prevents accidental character deletion
- Provides clear warnings when characters go missing
- Automatically recovers lost characters

### 2. Enhanced Prompts with Explicit Preservation Rules

**Files**: `World.fs`, `DungeonMaster.fs`, `Illustrator.fs`

Restructured all agent prompts with:

#### Visual Structure
- Used `???????????????` separator lines for critical sections
- Added `?? IMMUTABLE`, `? MUST PRESERVE`, `? UPDATE` hierarchies
- Created step-by-step workflows (STEP 1, STEP 2, etc.)

#### Explicit Rules
- **Before**: "Include all characters"
- **After**: Detailed sections explaining:
  - What NEVER changes (character type, name, description)
  - What MUST be preserved (all existing characters, inventories, etc.)
  - What to UPDATE (status, narrative, time)
  - What to ADD (new information from narrative)

#### Verification Steps
Each agent now has explicit verification steps before calling `set_world`:
```
BEFORE CALLING set_world, VERIFY:
? All characters from get_world are still present
? Player Characters are definitely still present
? Important items are accounted for
```

### 3. Context Injection in Prompts

**Files**: `DungeonMaster.fs`, `Illustrator.fs`

Now explicitly listing characters in prompts:

```fsharp
let characterList = 
    world.Characters 
    |> List.map (fun c -> $"- {c.Name} ({c.CharacterType}): {c.Status}")
    |> String.concat "\n"
```

Then including in agent prompts:
```
Characters present (verify you reference them appropriately):
- Thorin (PC): Healthy
- Gandalf (NPC): Healthy
- Goblin Scout (NPC): Wounded
```

**Benefits**:
- AI sees explicit character list before generating response
- Harder to "forget" characters when they're listed directly
- Provides current status information inline

### 4. Event Pruning System (NEW)

**File**: `World.fs`, `Program.fs`

Added `pruneOldEvents` function to keep RecentEvents manageable:
- Keeps most recent 15 events
- Runs every 5 turns
- Prevents context from becoming stale or overwhelming

### 5. Improved Agent Instructions Structure

#### World Evolution Agent (`applyNarrative`)
- **Before**: General "preserve existing facts" guidance
- **After**: 
  - 6-step workflow
  - Explicit character counts in prompt
  - Verification checklist before saving
  - Clear distinction between preserve/update/add

#### Action Application Agent (`applyAction`)
- **Before**: Basic application logic
- **After**:
  - Explicit status effect handling instructions
  - RecentEvents management
  - Clear preservation rules

#### Rules Agent (`takeAction`)
- **Before**: General evaluation guidance
- **After**:
  - Structured evaluation factors
  - Clear output format expectations
  - Emphasis on conciseness (leaving narrative to DM)

#### Illustrator Agent (`getSceneDescription`)
- **Before**: General scene description
- **After**:
  - Explicit character list injection
  - Warning about character omission consequences
  - Structured 4-section format (Scene, Atmosphere, Style, Composition)

### 6. Enhanced Console Output

**File**: `ConsoleOutput.fs`

Added `printWarning` function for critical issues:
```fsharp
let printWarning text = printColored ConsoleColor.Red text
```

## How The System Now Works

### Character Preservation Flow

```
1. Character Introduced
   ?
2. Added to characterManifest
   ?
3. Agent Updates World
   ?
4. setWorld called
   ?
5. verifyCharacterManifest checks
   ?
6a. All present ? Save
   |
6b. Characters missing ? WARNING + Restore from old world ? Save
```

### World State Update Flow

```
1. Agent calls get_world
   ?
2. Agent sees:
   - Current world state
   - Explicit character list (names, types, status)
   - Character count for verification
   ?
3. Agent generates update
   ?
4. Agent verifies before calling set_world:
   - All characters still present?
   - Player Characters definitely present?
   - Items accounted for?
   ?
5. setWorld validates and saves
```

## Prompt Engineering Techniques Applied

### 1. **Structural Emphasis**
- Visual separators (`???`) draw attention to critical sections
- Icons (??, ?, ??) provide quick visual categorization
- Markdown headers organize information hierarchy

### 2. **Explicit Consequences**
- "violations cause permanent data loss"
- "missing visual details result in poor illustrations"
- "Anything you miss is FORGOTTEN FOREVER"

### 3. **Checklists and Verification**
- Step-by-step workflows (STEP 1, STEP 2, etc.)
- Pre-action verification lists (? Check X, ? Check Y)
- Post-action validation reminders

### 4. **Context Injection**
- Provide exact numbers: "All 3 characters", "especially all 2 Player Characters"
- List names explicitly: "Character names: Thorin, Gandalf, Goblin Scout"
- Show current state inline rather than relying on tool calls

### 5. **Reduced Ambiguity**
- **Before**: "Include all characters"
- **After**: "Include EVERY character from the Characters list. Missing a character means they won't appear."

### 6. **Role Clarity**
- Each agent has a clear, specific job
- Explicitly state what is NOT their job (e.g., Rules Agent: "not to embellish narrative")
- Reduce scope confusion

## Additional Recommendations

### Further Improvements You Could Consider

#### 1. **Add a Summarization Agent**
After every 10-15 turns, have an agent create a "story so far" summary that includes:
- All characters and their current status
- Major events and decisions
- Active quests and goals
- Current location and situation

This summary could be injected into prompts to provide compact context.

#### 2. **Implement a "World Snapshot" System**
Save complete world state to disk every N turns:
```fsharp
let saveWorldSnapshot turnNumber =
    let json = JsonSerializer.Serialize(world, options)
    File.WriteAllText($"worldstate_turn_{turnNumber}.json", json)
```

Benefits:
- Manual recovery if something goes wrong
- Ability to analyze how state evolves
- Could load previous states if needed

#### 3. **Add a "Fact Checker" Agent**
After world state updates, have a lightweight agent verify:
```
- Character count matches previous turn (or explain changes)
- No new characters appeared without explanation
- All items are accounted for
- Quest states haven't randomly changed
```

#### 4. **Use Temperature=0 for World State Agents**
For the agents that modify world state (`applyNarrative`, `applyAction`, `initWorldState`), consider using temperature=0 or very low temperature for maximum consistency.

#### 5. **Implement a "Gentle Reminder" System**
Every 3-5 turns, inject a reminder into the DM prompt:
```
REMINDER: Characters in scene:
- Thorin (PC) - Warrior with axe
- Gandalf (NPC) - Wizard mentor
- etc.
```

#### 6. **Character Relationship Tracking**
Add a `Relationships` field to World:
```fsharp
type Relationship = {
    Character1: string
    Character2: string
    Description: string  // "allies", "enemies", "mentor/student", etc.
}
```

This helps AI understand character dynamics and makes them less likely to forget important NPCs.

#### 7. **Separate NPC Tracking**
Create a dedicated NPC registry with more persistent information:
```fsharp
type NPCProfile = {
    Name: string
    FirstAppearanceTurn: int
    LastSeenTurn: int
    Role: string  // "quest giver", "merchant", "antagonist", etc.
    Notable: bool  // Mark important NPCs
}
```

#### 8. **Add Validation Logging**
Log every validation check to a file:
```fsharp
let logValidation message =
    File.AppendAllText("validation_log.txt", $"[{DateTime.Now}] {message}\n")
```

This helps you understand patterns in what gets lost and when.

## Testing Recommendations

### Stress Tests to Run

1. **Character Persistence Test**
   - Create 5-6 characters (mix of PCs and NPCs)
   - Play 20+ turns
   - Verify all characters still present

2. **Complex Inventory Test**
   - Give characters many items
   - Have items moved between characters and environment
   - Verify no items duplicated or lost

3. **Long Session Test**
   - Play 50+ turns
   - Check if RecentEvents stays manageable
   - Verify performance doesn't degrade

4. **Status Effect Test**
   - Apply multiple status effects with different durations
   - Verify they expire correctly
   - Check they're not accidentally removed early

## Expected Improvements

Based on these changes, you should see:

1. **Reduced Character Loss**: The manifest + verification system catches and prevents character omissions
2. **Better Consistency**: Explicit prompts guide AI more clearly on what to preserve
3. **Easier Debugging**: Clear console output shows when validation catches issues
4. **More Accurate Illustrations**: Character list injection means all characters more likely to appear
5. **Better Context Management**: Event pruning keeps prompts focused on recent history

## Files Modified

1. `RPGGen\World.fs` - Major enhancements to preservation logic
2. `RPGGen\DungeonMaster.fs` - Enhanced prompts and character list injection
3. `RPGGen\Illustrator.fs` - Character list injection for scene descriptions
4. `RPGGen\Program.fs` - Event pruning integration
5. `RPGGen\ConsoleOutput.fs` - Warning output function

## Backward Compatibility

All changes are backward compatible:
- Existing game state structure unchanged
- New validation is additive (warns but doesn't break)
- Character manifest starts empty and builds as characters are introduced

## Performance Impact

Minimal:
- Character manifest is a small Set
- Verification is O(n) where n = character count (typically < 20)
- Event pruning happens every 5 turns
- No additional AI calls added

---

## Quick Reference: Key Improvements

| Problem | Solution | Location |
|---------|----------|----------|
| Characters disappearing | Character manifest + validation | `World.fs` |
| Vague preservation rules | Structured prompts with explicit sections | All agent prompts |
| No context about who's present | Character list injection in prompts | `DungeonMaster.fs`, `Illustrator.fs` |
| RecentEvents becoming stale | Periodic event pruning | `World.fs`, `Program.fs` |
| No visibility into issues | Enhanced console output + warnings | `ConsoleOutput.fs`, `World.fs` |
| No verification of updates | Pre-save verification checklists | `World.fs` agent prompts |

---

## Conclusion

These changes implement a **defense-in-depth** strategy:

1. **Prevention** (explicit prompts) - Guide AI to preserve information
2. **Detection** (validation) - Catch when information is lost
3. **Recovery** (automatic restoration) - Fix losses when they occur
4. **Visibility** (logging/warnings) - Make issues obvious

This multi-layered approach should significantly reduce instances of characters and details being forgotten or removed.
