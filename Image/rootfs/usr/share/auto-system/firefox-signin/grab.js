(function () {
  const pattern = /(?:^|\s)([A-Za-z0-9_-]{16,}#[A-Za-z0-9_-]{16,})(?:\s|$)/;
  let sent = "";
  function look() {
    if (!location.pathname.includes("callback") && !location.pathname.includes("code")) {
      return;
    }
    const match = pattern.exec(document.body ? document.body.innerText : "");
    if (match && match[1] !== sent) {
      sent = match[1];
      browser.runtime.sendMessage({ code: sent });
    }
  }
  setInterval(look, 700);
  look();
})();
