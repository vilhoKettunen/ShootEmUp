/* Reusable recall-quiz widget. Immediate feedback, equal-length options, answer position varies by data. */
(function () {
  function initQuiz(root) {
    var answered = 0, correct = 0;
    var scoreEl = root.querySelector('.score');

    root.querySelectorAll('.q').forEach(function (q) {
      var right = q.getAttribute('data-answer');
      q.querySelectorAll('.opt').forEach(function (btn) {
        btn.addEventListener('click', function () {
          if (q.classList.contains('answered')) return;
          q.classList.add('answered');
          answered++;
          var ok = btn.getAttribute('data-id') === right;
          if (ok) { correct++; btn.classList.add('chosen-good'); }
          else {
            btn.classList.add('chosen-bad');
            var good = q.querySelector('.opt[data-id="' + right + '"]');
            if (good) good.classList.add('chosen-good');
          }
          if (scoreEl) scoreEl.textContent = 'Recall score: ' + correct + ' / ' + answered;
        });
      });
    });
  }

  window.initQuiz = initQuiz;
  document.addEventListener('DOMContentLoaded', function () {
    document.querySelectorAll('.quiz').forEach(initQuiz);
  });
})();
