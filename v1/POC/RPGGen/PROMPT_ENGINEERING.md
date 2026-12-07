# Prompt Engineering Best Practices Applied

This document explains the specific prompt engineering techniques used to improve AI consistency in your RPG game.

## Core Principles

### 1. **Explicit Over Implicit**
**Before**: "Include all characters"  
**After**: "Include EVERY character from the Characters list. Missing a character means they won't appear in the illustration."

**Why it works**: LLMs respond better to explicit consequences than vague requests.

---

### 2. **Visual Structure & Hierarchy**

```
CRITICAL PRESERVATION RULES (violations cause permanent data loss):
???????????????????????????????????????????????????????????????

?? IMMUTABLE (NEVER CHANGE):
- Character.CharacterType (PC or NPC designation)
- Character.Name (exact name spelling)

? MUST PRESERVE (unless narrative explicitly contradicts):
- ALL existing characters (especially Player Characters)
- Character inventories and equipment

? UPDATE BASED ON NARRATIVE:
- Character.Status (if health/condition changes)
- SceneNarrative (ALWAYS update to current situation)

?? SPECIAL RULES:
- NEVER remove Player Characters (PCs)
```

**Why it works**:
- Visual separators (`???`) draw attention
- Icons (??, ?, ??) provide instant categorization
- Hierarchical structure makes scanning easier
- White space improves readability

---

### 3. **Step-by-Step Workflows**

```
WORKFLOW:
???????????????????????????????????????????????????????????????
STEP 1: Call get_world to load the current canonical state
STEP 2: Review the current state and understand what exists
STEP 3: Read the DM's narrative response for new information
STEP 4: Evolve the world state incrementally
STEP 5: Verify no critical information was lost
STEP 6: Call set_world with the evolved state
???????????????????????????????????????????????????????????????
```

**Why it works**:
- Sequential steps reduce cognitive load
- Numbered steps provide clear order
- Each step has a specific, achievable goal
- Verification step catches errors before committing

---

### 4. **Context Injection**

**Before**: Rely on AI to call get_world and remember everything  
**After**: Inject critical information directly into prompt:

```
STEP 2: Note the following from current state:
- Number of characters: 3
- Number of Player Characters: 2
- Character names: Thorin, Gandalf, Goblin Scout
```

**Why it works**:
- Removes cognitive load of remembering counts
- Makes expectations explicit
- Provides concrete numbers to verify against
- Reduces tool call failures

---

### 5. **Verification Checklists**

```
BEFORE CALLING set_world, VERIFY:
? All 3 characters are still present (especially all 2 Player Characters)
? If any character is missing, ADD THEM BACK with their previous state
? Important items are accounted for
? SceneNarrative reflects current situation
```

**Why it works**:
- Checkboxes create mental commitment
- Concrete numbers to check against
- Specific remediation steps if check fails
- Creates a "pause and review" moment

---

### 6. **Consequence Framing**

**Before**: "Be thorough"  
**After**: "Anything you miss is FORGOTTEN FOREVER"

**Also used**:
- "violations cause permanent data loss"
- "Missing a character means they won't appear in the illustration"
- "missing visual details result in poor illustrations"

**Why it works**:
- Makes stakes concrete and immediate
- Personal responsibility framing
- Clear cause-and-effect relationship
- Emphasizes permanence of decisions

---

### 7. **Role Clarity & Scope Limitation**

**Rules Agent**:
```
Keep it concise - this is for game rules, not narrative embellishment.
The DM will handle the storytelling.
```

**Why it works**:
- Prevents scope creep
- Reduces unnecessary verbosity
- Makes each agent's job crystal clear
- Improves consistency by specialization

---

### 8. **Explicit Examples**

**Status Effect Duration**:
```
Examples: "for 1 hour" ? +1 hour, "for 30 minutes" ? +30 minutes, "for 2 days" ? +2 days
```

**Time Advancement**:
```
Advance TimeOfDay realistically (consider: conversation=1-5min, combat=1-10min, travel=30min-hours, rest=hours)
```

**Why it works**:
- Concrete examples anchor understanding
- Shows expected format clearly
- Reduces ambiguity in interpretation
- Provides a reference point

---

### 9. **Repetition of Critical Points**

**Character Preservation** appears in:
1. CRITICAL PRESERVATION RULES section
2. WORKFLOW steps
3. Verification checklist
4. Inline prompt reminders

**Why it works**:
- Repetition reinforces importance
- Different contexts catch different attention modes
- Reduces chance of missing critical information
- Creates redundancy in understanding

---

### 10. **Differentiation of Information Types**

Clearly separated:
- **IMMUTABLE** (never changes)
- **MUST PRESERVE** (keep unless contradicted)
- **UPDATE** (change based on narrative)
- **ADD** (new information)

**Why it works**:
- Reduces confusion about what to do with each piece of data
- Clear decision tree for handling information
- Prevents accidental overwrites
- Makes incremental updates clearer

---

### 11. **Mandatory Tool Call Enforcement**

**Before**: "You should call get_world"  
**After**: "STEP 1: Use get_world tool RIGHT NOW to load current state"

Also: "CRITICAL: You MUST call get_world tool FIRST before every response"

**Why it works**:
- Imperative language creates urgency
- Position as first step makes it unavoidable
- "RIGHT NOW" adds temporal immediacy
- ALL CAPS draws attention

---

### 12. **Specific Formatting Instructions**

**Illustrator**:
```
Your prompt MUST include these sections:

## Scene
- Main subject(s) with detailed physical descriptions
- Key environmental elements from the current location

## Atmosphere & Lighting
- Time of day effects on lighting

## Style & Aesthetic
- Art style (e.g., fantasy illustration, painterly)

## Composition
- Camera angle/perspective
```

**Why it works**:
- Structured output is easier to parse
- Headers ensure completeness
- Bullet points encourage thoroughness
- Examples guide interpretation

---

### 13. **Incremental Update Framing**

"This is INCREMENTAL evolution - preserve existing state, add/update only what changed"

**Why it works**:
- Prevents wholesale replacements
- Encourages delta thinking
- Reduces cognitive load
- Makes task more manageable

---

### 14. **Negative Examples (What NOT to do)**

```
Rules:
- Never describe player actions or decisions (only their outcomes)
- Be creative but consistent with world facts
```

```
?? SPECIAL RULES:
- NEVER remove Player Characters (PCs)
- An item is EITHER in environment OR in inventory, NEVER both
```

**Why it works**:
- Negative constraints are sometimes clearer
- Prevents common mistakes
- Complements positive instructions
- Creates boundaries

---

### 15. **Justification & Reasoning**

**Status Effects**: "They are cleaned up separately - do NOT remove them"  
**TimeOfDay**: "ALWAYS advance by realistic amount based on action duration"

**Why it works**:
- Explains the "why" behind rules
- Prevents well-intentioned violations
- Creates understanding, not just compliance
- Reduces questions and hesitation

---

## Application to Local Models

These techniques are especially important for local/smaller models because:

1. **Limited Context Window**: Explicit information reduces need for recall
2. **Weaker Reasoning**: Step-by-step guides reduce cognitive demands
3. **Instruction Following**: Clear structure makes following easier
4. **Consistency**: Repetition and verification improve reliability

---

## Measuring Effectiveness

Track these metrics to see improvement:

### Quantitative
- Character preservation rate (should approach 100%)
- Automatic restoration events (should be rare)
- Warning messages (should decrease over time)
- Turn completion without errors

### Qualitative
- Narrative consistency (do characters stay in scene?)
- Illustration accuracy (all characters present?)
- World state coherence (logical progression?)
- Player satisfaction (fewer "wait, where did X go?" moments)

---

## Iterative Improvement

If you still see issues:

1. **Identify the pattern**: Which agent? What kind of information?
2. **Add explicit rule**: Create specific guidance for that case
3. **Add verification**: Check for that specific issue
4. **Add context injection**: Provide the information directly
5. **Test and measure**: Did it improve?

---

## Key Takeaways

? **Be explicit** - Don't assume AI knows what you mean  
? **Use structure** - Visual hierarchy guides attention  
? **Provide context** - Don't make AI remember everything  
? **Verify everything** - Checklists catch errors  
? **Show consequences** - Make stakes clear  
? **Repeat critical points** - Redundancy helps  
? **Give examples** - Concrete beats abstract  
? **Separate concerns** - Each agent has one job  
? **Use imperatives** - "Do X NOW" beats "maybe do X"  
? **Explain reasoning** - Understanding beats blind compliance  

---

## Final Note

These techniques transform prompts from:
- "Try to do the right thing"

To:
- "Here's exactly what to do, how to do it, what to check, and what happens if you don't"

The more structure and clarity you provide, the better the AI performs - especially with smaller/local models.
