// n8n LLM Integration - Client-side JavaScript

// Character counter for query textarea
function updateCharCounter() {
    const textarea = document.getElementById('Query');
    const counter = document.getElementById('charCounter');
    if (textarea && counter) {
        const length = textarea.value.length;
        const maxLength = textarea.getAttribute('maxlength') || 4000;
        counter.textContent = `${length} / ${maxLength} characters`;
    }
}

// Copy response to clipboard
function copyResponse() {
    const responseText = document.getElementById('responseText');
    if (responseText) {
        navigator.clipboard.writeText(responseText.textContent).then(() => {
            const copyBtn = event.target;
            const originalText = copyBtn.textContent;
            copyBtn.textContent = 'Copied!';
            copyBtn.classList.add('copied');
            setTimeout(() => {
                copyBtn.textContent = originalText;
                copyBtn.classList.remove('copied');
            }, 2000);
        });
    }
}

// Initialize on page load
document.addEventListener('DOMContentLoaded', function() {
    updateCharCounter();
});
