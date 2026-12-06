// 通用 Ajax 辅助函数
async function postJson(url, data) {
    const res = await fetch(url, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            'RequestVerificationToken': getAntiForgeryToken()
        },
        body: JSON.stringify(data || {})
    });
    if (res.status === 401) {
        window.location.href = '/Account/Login';
        throw new Error('未登录');
    }
    const ct = res.headers.get('content-type') || '';
    if (ct.indexOf('application/json') >= 0) {
        return res.json();
    }
    return res.text();
}

function getAntiForgeryToken() {
    const el = document.querySelector('input[name="__RequestVerificationToken"]');
    return el ? el.value : '';
}

// 收藏切换（Ajax）
async function toggleFavorite(goodsId, btn) {
    try {
        const data = await postJson('/Favorite/Toggle', { goodsId: goodsId });
        if (data.success) {
            btn.classList.toggle('faved', data.isFavorited);
            btn.textContent = data.isFavorited ? '已收藏' : '收藏';
        } else {
            alert(data.message || '操作失败');
        }
    } catch (e) {
        console.error(e);
    }
}

// 提交评论（Ajax）
async function submitComment(goodsId) {
    const input = document.getElementById('commentContent');
    const rating = document.getElementById('commentRating');
    if (!input || !input.value.trim()) { alert('请输入评论内容'); return; }
    try {
        const data = await postJson('/Comment/Create', {
            goodsId: goodsId,
            content: input.value.trim(),
            rating: rating ? parseInt(rating.value) : 5
        });
        if (data.success) {
            location.reload();
        } else {
            alert(data.message || '评论失败');
        }
    } catch (e) {
        console.error(e);
    }
}

// 搜索自动补全（Ajax）：300ms 防抖、≥2 字才请求、最多 8 条、键盘可操作
async function setupSearchSuggest(inputId, listId) {
    const input = document.getElementById(inputId);
    const list = document.getElementById(listId);
    if (!input || !list) return;
    let timer = null;
    let activeIndex = -1;
    function clearSuggest() { list.innerHTML = ''; list.style.display = 'none'; activeIndex = -1; }
    input.addEventListener('input', () => {
        clearTimeout(timer);
        const kw = input.value.trim();
        if (kw.length < 2) { clearSuggest(); return; }
        timer = setTimeout(async () => {
            try {
                const res = await fetch('/Search/Suggest?keyword=' + encodeURIComponent(kw));
                if (!res.ok) { clearSuggest(); console.error('suggest http ' + res.status); return; }
                const items = (await res.json()).slice(0, 8);
                list.innerHTML = '';
                activeIndex = -1;
                if (!items.length) {
                    const li = document.createElement('li');
                    li.className = 'suggest-empty';
                    li.textContent = '没有匹配的商品';
                    list.appendChild(li);
                } else {
                    items.forEach(it => {
                        const a = document.createElement('a');
                        a.href = '/Goods/Details/' + it.id;
                        a.textContent = it.title;
                        list.appendChild(a);
                    });
                }
                list.style.display = 'block';
            } catch (e) { clearSuggest(); console.error(e); }
        }, 300);
    });
    input.addEventListener('keydown', (e) => {
        const links = Array.from(list.querySelectorAll('a'));
        if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
            if (!links.length) return;
            e.preventDefault();
            activeIndex = e.key === 'ArrowDown'
                ? (activeIndex + 1) % links.length
                : (activeIndex - 1 + links.length) % links.length;
            links.forEach((a, i) => a.classList.toggle('active', i === activeIndex));
        } else if (e.key === 'Enter' && activeIndex >= 0 && links[activeIndex]) {
            e.preventDefault();
            window.location.href = links[activeIndex].href;
        } else if (e.key === 'Escape') {
            clearSuggest();
        }
    });
    document.addEventListener('click', (e) => {
        if (!list.contains(e.target) && e.target !== input) list.style.display = 'none';
    });
}
