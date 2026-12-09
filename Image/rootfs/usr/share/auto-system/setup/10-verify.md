# Final check

Estimate: 40

Goal: confirm the finished system works as a whole, then tell the user what they have.

Do this: run `autoctl outputs`, make sure the primary monitor is the one the user normally looks at, and take a screenshot of each monitor to confirm the control screen shows. Make sure `systemctl is-system-running` is not degraded because of something you installed; fix or report what is. Finally write a short plain summary for the user: what was installed, what hardware was found, and anything they still need to do themselves.
