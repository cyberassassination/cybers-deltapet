import AppKit

let app = NSApplication.shared
app.setActivationPolicy(.accessory)
#if QA
try runTests()
#else
// Launch Services normally reopens the current instance. Also guard explicit
// launches of another copy, allowing only a hand-off from the named predecessor.
let current = NSRunningApplication.current
let arguments = CommandLine.arguments
func argument(after flag: String) -> String? {
    guard let i = arguments.firstIndex(of:flag), arguments.indices.contains(i+1) else { return nil }
    return arguments[i+1]
}
let predecessorPID = argument(after:"--restart-from").flatMap { pid_t($0) }
let peers = (Bundle.main.bundleIdentifier.map {
    NSRunningApplication.runningApplications(withBundleIdentifier:$0)
} ?? []).filter { $0 != current && !$0.isTerminated }
let predecessor = peers.first { $0.processIdentifier == predecessorPID }
if peers.contains(where:{ $0 != predecessor && ($0.isFinishedLaunching || $0.processIdentifier < current.processIdentifier) }) {
    exit(0)
}

let art = try Library(folder:Bundle.main.resourceURL!)
let party = Party(art:art)
app.delegate = party

func startParty() {
    party.run()
    if arguments.contains("--campfire") {
        let hero = party.active.contains(.susie) ? Hero.susie : party.pets.first(where:{party.active.contains($0.hero)})!.hero
        party.toggleCamp(at:hero)
        if let point = argument(after:"-campCenter") ?? UserDefaults.standard.string(forKey:"campCenter") {
            let coordinates = point.trimmingCharacters(in:CharacterSet(charactersIn:"\"' "))
            party.camp?.move(to:NSPointFromString(coordinates),party:party)
            party.sync()
        }
    }
}

if let predecessor {
    // Run AppKit so Launch Services can deliver its completion handler. Wait
    // for the old app to exit before showing any panels or playing the loop.
    let deadline = ProcessInfo.processInfo.systemUptime + 10
    Timer.scheduledTimer(withTimeInterval:0.05,repeats:true) { timer in
        if predecessor.isTerminated {
            timer.invalidate()
            startParty()
        } else if ProcessInfo.processInfo.systemUptime >= deadline {
            timer.invalidate()
            NSApp.terminate(nil)
        }
    }
} else {
    startParty()
}
app.run()
#endif
