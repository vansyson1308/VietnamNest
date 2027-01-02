// Search, printing and keys. Works from a folder, without a server or a network.
(() => {
  'use strict';
  const box = document.getElementById('tim');
  const list = document.getElementById('thay');
  const most = 12;

  // One letter in, one letter out, so a place in the result is the same place in the text.
  const fold = text => [...text.normalize('NFC').toLowerCase()]
    .map(letter => letter === 'đ' ? 'd' : letter.normalize('NFD')[0]).join('');
  const rows = (window.MUC_TIM || []).map(([url, page, heading, text]) =>
    ({ url, page, heading, text: text.normalize('NFC'), inHeading: fold(`${heading} ${page}`), inText: fold(text) }));
  let chosen = -1;

  const find = typed => {
    const words = fold(typed).split(/\s+/).filter(Boolean);
    const whole = words.join(' ');
    const exact = typed.normalize('NFC').toLowerCase().trim();
    return rows.map(row => {
      if (!words.every(word => row.inHeading.includes(word) || row.inText.includes(word)))
        return null;
      let score = words.filter(word => row.inHeading.includes(word)).length * 4;
      if (row.inHeading.includes(whole)) score += 10;
      if (row.inText.includes(whole)) score += 5;
      // "nền" and "nen" both find "nền"; typed with its accents, the right word comes first.
      if (`${row.heading} ${row.text}`.toLowerCase().includes(exact)) score += 6;
      return { row, words, whole, score };
    }).filter(Boolean).sort((a, b) => b.score - a.score).slice(0, most);
  };

  const snippet = ({ row, words, whole }) => {
    const part = document.createElement('small');
    const word = row.inText.includes(whole) ? whole : words.find(item => row.inText.includes(item));
    const at = word ? row.inText.indexOf(word) : 0;
    const from = at < 50 ? 0 : row.text.lastIndexOf(' ', at - 40) + 1;
    part.append(from ? '… ' : '', row.text.slice(from, at));
    if (word) {
      const mark = document.createElement('mark');
      mark.textContent = row.text.slice(at, at + word.length);
      part.append(mark);
    }
    const rest = at + (word ? word.length : 0);
    part.append(row.text.slice(rest, rest + 90), row.text.length > rest + 90 ? ' …' : '');
    return part;
  };

  const show = () => {
    const typed = box.value.trim();
    chosen = -1;
    list.replaceChildren();
    list.hidden = typed.length < 2;
    if (list.hidden)
      return;
    const found = find(typed);
    for (const item of found) {
      const link = document.createElement('a');
      const title = document.createElement('strong');
      link.href = item.row.url;
      title.textContent = item.row.heading === item.row.page || item.row.url.indexOf('#') < 0
        ? item.row.heading : `${item.row.heading} (${item.row.page})`;
      link.append(title, snippet(item));
      const line = document.createElement('li');
      line.append(link);
      list.append(line);
    }
    if (found.length === 0) {
      const none = document.createElement('p');
      none.textContent = 'Không thấy. Thử gõ ít chữ hơn, không cần gõ dấu.';
      list.append(none);
    }
  };

  const choose = step => {
    const lines = [...list.querySelectorAll('li')];
    if (lines.length === 0)
      return;
    chosen = (chosen + step + lines.length) % lines.length;
    lines.forEach((line, i) => line.classList.toggle('chon', i === chosen));
    lines[chosen].scrollIntoView({ block: 'nearest' });
  };

  box.addEventListener('input', show);
  box.addEventListener('focus', show);
  box.addEventListener('keydown', event => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      choose(event.key === 'ArrowDown' ? 1 : -1);
    } else if (event.key === 'Enter') {
      list.querySelectorAll('a')[Math.max(0, chosen)]?.click();
      list.hidden = true;
    } else if (event.key === 'Escape') {
      box.value = '';
      list.hidden = true;
      box.blur();
    }
  });
  document.addEventListener('click', event => {
    if (!event.target.closest('.tim') || event.target.closest('#thay a'))
      list.hidden = true;
  });
  document.addEventListener('keydown', event => {
    if (event.target === box || event.ctrlKey || event.altKey || event.metaKey)
      return;
    if (event.key === '/') {
      event.preventDefault();
      box.focus();
      box.select();
    } else if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
      document.querySelector(`a[rel=${event.key === 'ArrowLeft' ? 'prev' : 'next'}]`)?.click();
    }
  });
  document.getElementById('nut-in').addEventListener('click', () => window.print());
})();
