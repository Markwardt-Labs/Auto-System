# Phone access

`auto-remote` (`Remote/`) serves one web page on the local network with the sessions, the waiting questions, a box for a new request and a stop button. It is a client of the agent service like the shell, and depends only on `Core`. It is off until turned on (Configuration page or `systemctl enable --now auto-remote`).

Whoever is paired can direct an agent that runs the computer, so:

- It speaks only TLS, with a certificate it makes itself; the fingerprint is shown when pairing.
- A device is paired with an eight digit code made on the computer, valid for ten minutes and voided by five wrong tries, and then holds a random token. Only hashes are stored, readable by the service's account alone. `pair` and `unpair` run beside the serving process, so each change locks the file, and a request that changes nothing does not write it.
- Every other request without a token is refused; `unpair` forgets all devices.

It is made for the home network and does not reach through routers. `notify <https address>` posts "the agent asks something" (never the question) to a push service the user chose, so that a phone can tell them to look; one that could not be sent is tried again.
