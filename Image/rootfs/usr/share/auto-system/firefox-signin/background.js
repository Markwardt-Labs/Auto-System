browser.runtime.onMessage.addListener((message) => {
  fetch("http://127.0.0.1:47285/code", { method: "POST", body: message.code, headers: { "Content-Type": "text/plain" } }).catch(() => {});
});
