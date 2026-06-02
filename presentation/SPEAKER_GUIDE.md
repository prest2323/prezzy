# 🎤 Speaker Guide — "Reading a Game's Memory"

**Goal:** 5 minutes. Teach the class what computer memory is, then show how you used it to build your tool. You don't have to memorize this — read it, then say it in your own words.

**Before you start:** open the deck, press **⛶ Enter fullscreen** on slide 1. Advance with the **›** button (bottom-left) or the right-arrow key. There are 11 slides (~25–30 seconds each).

---

## ⏱️ The 30-second version (if you blank out)
> "Every running program keeps its data in memory — RAM. A game stores every player's position there. Windows normally walls programs off from each other, but it has functions that let one program read another's memory. I used those to read enemy positions out of a game, did some math to turn their 3D location into a 2D spot on screen, and drew boxes on them. The hardest part was a bug where I read the camera numbers in the wrong order."

---

## Slide-by-slide script

### 1 · Title — "Reading a game's memory"
**Say:** "I've always wondered how game cheats can see players through walls. So I spent four days building one to find out — and to learn how computer memory actually works. I'll teach you memory first, then show you what I built."
**Bullet:** This is the hook. Topic = memory / how programs share data. *(Rubric: why I chose it.)*

### 2 · Why — "How does a cheat see through walls?"
**Say:** "It's not magic. The game itself already knows where every player is — it has to, to draw them. That info sits in memory. I wanted to learn how a *second* program could reach in and read it."
**Animation — tap "Turn ESP on":** "Watch — the enemy is hidden behind the wall. When I turn the overlay on, a box appears right on top of them, because I'm reading their position from memory, not from the screen."

### 3 · What is memory — "A brain and a notebook"
**Say:** "Two parts. The **CPU** is the brain — it does the thinking. The **RAM** is the notebook — it's where the CPU writes down everything it's working on right now. Your health, your ammo, every enemy's position — all just numbers in that notebook."
**Animation — the orange byte sliding along the line:** "That little block is a value being read from RAM into the CPU. The CPU does this billions of times a second."

### 4 · Isolation — "Each program gets its own private notebook"
**Say:** "Here's the catch. The operating system gives every app its own private section of RAM and walls it off. Normally one app can't read another's — that's basic security."
**Animation — tap "Chrome: read the game":** "If Chrome tries to read the game's memory, the OS blocks it — access denied."

### 5 · The key — "Windows will hand you a key"
**Say:** "But if you ask the operating system the right way, it gives you permission. It's just three built-in functions: **OpenProcess** gets the key, **ReadProcessMemory** reads a value out, and **WriteProcessMemory** could even change it."
**Animation — tap the step button:** "Step one, OpenProcess — the lock pops open. Step two, ReadProcessMemory — the value, 100 health, flows out into my program. That's the whole doorway."

### 6 · What I built — "Four steps, 144 times a second"
**Say:** "Everything after that is just using that key over and over. My program loops four steps: read each enemy's position, read the game's camera numbers, do the math to turn 3D into a 2D screen point, and draw a box. It runs about 144 times a second so the boxes stay glued to players."
**Animation — the glowing pulse running down the steps:** "That's the loop running. ~1,200 lines of C#."

### 7 · Offsets — "The game moves, the distance doesn't"
**Say:** "The surprising part: the exact spot where the game loads into memory is different *every time* you open it. So I can't just memorize an address. But the player data is always the same fixed distance from the start — that distance is called an **offset**, and it never changes."
**Animation — drag the slider / hit "Relaunch the game":** "Watch — the start address jumps all over the place, but the orange gap, the offset, stays exactly the same. So I store the offset, not the address, and it works every launch."

### 8 · The hardest part — "The bug that cost me an hour"
**Say:** "My console said it found 7 enemies, but the screen drew zero. The camera math needs 16 numbers. I read them across in rows — the game actually stores them down in columns. Same numbers, wrong order, so every answer was quietly wrong."
**Animation — tap "rows" vs "columns":** "In rows, the box lands way off screen. Switch to columns, and it snaps right onto the enemy. **Lesson: when the output is silently wrong, question your assumptions, not just your code.**"

### 9 · 3D → 2D — "From a 3D world to a 2D box"
**Say:** "You're in a 3D world but your screen is flat. So for every enemy the game multiplies their position by a 'camera' to get the exact pixel they belong on."
**Animation — drag "Move enemy":** "On the left is a top-down view — me, my field of view, and an enemy. On the right is what I'd see. As the enemy moves, the box tracks them across the screen, and slides off the edge when they leave my view. Do that for every enemy, 144 times a second — that's the ESP."

### 10 · Demo — the screenshot
**Say:** "Here's it running: red boxes on enemies, a health bar on each, names, a radar — all drawn from numbers read straight out of the game's memory."
**Bullet:** Be honest if asked — this is a reference capture of the same kind of overlay. *(Rubric: demo / artifact.)*

### 11 · Reflection — "AI helped me start, I had to finish"
**Say:** "Claude wrote the boilerplate and the project skeleton. But I had to figure out the offsets for my game, the columns-versus-rows bug, why the overlay was empty, and every crash. Next I'd make it find the offsets automatically. Biggest takeaway: **you don't really understand something until you've built a broken version of it a few times first.** Thanks — any questions?"

---

## 🎬 How to explain the animations in one line each
- **Slide 2 (ESP toggle):** "Reading position from memory, not from the screen — that's why it sees through walls."
- **Slide 3 (byte on the wire):** "The CPU constantly pulling values out of RAM."
- **Slide 4 (denied):** "The OS blocking one app from reading another."
- **Slide 5 (lock opens, value flows):** "Asking the OS for a key, then reading a value out."
- **Slide 6 (pulse loop):** "The four steps repeating ~144×/second."
- **Slide 7 (slider + relaunch):** "Address changes every launch; the offset (the gap) never does."
- **Slide 8 (rows→columns):** "Same 16 numbers, wrong order = box off-screen; right order = box on target."
- **Slide 9 (top-down + screen):** "Turning a 3D world position into a 2D pixel; the box tracks the enemy and slides off when they leave view."

---

## ✅ Checklist (hits all 6 rubric categories)
1. **Why I chose it** → slides 1–2
2. **What I did / process** → slides 5–6
3. **What I learned** → slides 3–4 (memory), 7 (offsets), 8 (the bug)
4. **Hardest part + what's next** → slides 8, 11
5. **Demo / artifact** → slides 9 (live) + 10 (screenshot)
6. **Reflection** → slide 11

## 💡 Delivery tips
- Talk *to the class*, glance at the screen, not the floor.
- Let each animation finish before you move on — give it a beat.
- If something crashes or freezes: say "this is live, give it a sec" and reload. That's honest and fine.
- Practice once out loud with a timer. Aim for 4:30 so you have buffer.
