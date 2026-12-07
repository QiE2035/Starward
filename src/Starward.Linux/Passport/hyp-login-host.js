(function () {
    localStorage.clear();
    if (window.__swHostInstalled) { return; }
    window.__swHostInstalled = true;

    var listeners = {};
    var pending = {};
    var seq = 0;

    function post(obj) {
        try { window.chrome.webview.postMessage(JSON.stringify(obj)); } catch (e) { }
    }

    function resolve(id, json, error, message) {
        var options = pending[id];
        if (!options) { return; }
        delete pending[id];
        if (error === undefined || error === null) {
            try { options.onSuccess(json); } catch (e) { }
        }
        else {
            try { options.onFailure(error, message); } catch (e) { }
        }
    }

    function emit(name, payload) {
        var callback = listeners[name];
        post({ kind: 'emitted', name: name, hasListener: !!callback, payload: payload });
        if (!callback) { return; }
        try { callback(payload); } catch (e) { }
    }

    var receiverAttached = false;
    function attachReceiver() {
        if (receiverAttached) { return true; }
        try {
            if (!window.chrome || !window.chrome.webview) { return false; }
            window.chrome.webview.addEventListener('message', function (e) {
                var message = e.data;
                if (!message || !message.kind) { return; }
                if (message.kind === 'resolve') { resolve(message.id, message.json, message.error, message.message); }
                else if (message.kind === 'event') { emit(message.name, message.payload); }
            });
            receiverAttached = true;
            return true;
        } catch (e) { return false; }
    }

    window.HYPClient = {
        invokeMethod: function (name) {
            post({ kind: 'invoke', name: name, arg: arguments.length > 1 ? arguments[1] : null });
        },
        addEventListener: function (name, callback) {
            listeners[name] = callback;
            post({ kind: 'listen', name: name });
        },
        removeEventListener: function (name) {
            delete listeners[name];
            post({ kind: 'unlisten', name: name });
        }
    };

    window.CefViewQuery = function (options) {
        var id = 'q' + (++seq);
        pending[id] = options;
        var action = null;
        try { action = JSON.parse(options.request).action; } catch (e) { }
        post({ kind: 'query', id: id, action: action, request: options.request });
    };

    var REGISTER_URL = 'https://account.hoyoverse.com/#/login';

    document.addEventListener('click', function (e) {
        var target = e.target;
        if (!target || !target.closest) { return; }
        var popup = document.getElementById('hyp-account-popup');
        if (!popup || !popup.contains(target)) { return; }

        if (target.closest('.el-dialog__headerbtn')) {
            post({ kind: 'invoke', name: 'exitApp' });
            return;
        }

        var register = target.closest('a.to-register-link');
        if (register) {
            e.preventDefault();
            e.stopPropagation();
            window.HYPClient.invokeMethod('openInBrowser', { url: REGISTER_URL });
        }
    }, true);

    if (!attachReceiver()) {
        var timer = setInterval(function () {
            if (attachReceiver()) { clearInterval(timer); }
        }, 20);
    }
})();

(function () {
    var CSS = '#root{opacity:0!important;visibility:hidden!important;pointer-events:none!important}'
        + 'html,body{background:transparent!important}'
        + '#hyp-account-popup .el-overlay{background:transparent!important}';

    var style = document.createElement('style');
    style.id = 'sw-login-only-style';
    style.textContent = CSS;

    function attach() {
        var host = document.head || document.documentElement;
        if (!host) {
            new MutationObserver(function (_, observer) {
                if (attach()) { observer.disconnect(); }
            }).observe(document, { childList: true, subtree: true });
            return false;
        }
        host.appendChild(style);
        return true;
    }

    attach();
})();

// Surface page errors to the host: the bundle swallows them behind a generic "碰到问题" card, and
// without this the only symptom is a blank card. Sent as an invoke so the existing host handler
// logs it alongside the other page callbacks.
(function () {
    function send(payload) {
        try {
            window.chrome.webview.postMessage(JSON.stringify(payload));
        } catch (e) { }
    }

    window.addEventListener('error', function (event) {
        var error = event.error || {};
        send({
            kind: 'invoke',
            name: 'pageError',
            args: {
                message: String(event.message || ''),
                source: String(event.filename || ''),
                line: event.lineno || 0,
                stack: String(error && error.stack || '')
            }
        });
    }, true);

    window.addEventListener('unhandledrejection', function (event) {
        var reason = event.reason || {};
        send({
            kind: 'invoke',
            name: 'pageRejection',
            args: {
                message: String(reason && reason.message || reason || ''),
                stack: String(reason && reason.stack || '')
            }
        });
    });
})();
