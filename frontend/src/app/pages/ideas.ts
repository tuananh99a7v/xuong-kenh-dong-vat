import { Component, computed, inject, signal } from '@angular/core';
import { Assistant } from '../core/assistant';
import { FORMATS, GROUPS } from '../core/catalog';
import { Idea } from '../core/models';
import { fold } from '../core/script-text';
import { Store } from '../core/store';
import { Toast } from '../core/toast';
import { VideoActions } from '../core/video-actions';
import { IdeaCard } from '../shared/idea-card';

const EMPTY_FORM = { hook: '', animal: '', fact: '', sources: '', group: 'viet-nam' };

@Component({
  selector: 'app-ideas',
  imports: [IdeaCard],
  templateUrl: './ideas.html',
})
export class Ideas {
  protected readonly store = inject(Store);
  protected readonly assistant = inject(Assistant);
  protected readonly actions = inject(VideoActions);
  private readonly toast = inject(Toast);

  protected readonly groups = Object.entries(GROUPS).map(([id, name]) => ({ id, name }));
  protected readonly formats = Object.entries(FORMATS).map(([id, name]) => ({ id, name }));
  protected readonly chips = [
    { id: '', name: 'Tất cả' },
    ...this.groups,
    { id: 'mine', name: 'Của tôi' },
  ];

  protected readonly query = signal('');
  protected readonly group = signal('');
  protected readonly format = signal('');
  protected readonly unusedOnly = signal(false);
  protected readonly topic = signal('');
  protected readonly form = signal(EMPTY_FORM);

  protected readonly seedCount = computed(
    () => this.store.ideas().filter((x) => x.origin === 'seed').length,
  );
  private readonly searchable = computed(() =>
    this.store.ideas().map((idea) => ({
      idea,
      text: fold([idea.hook, idea.animal, idea.englishName, idea.fact].join(' ')),
    })),
  );
  protected readonly found = computed(() => {
    const q = fold(this.query().trim());
    const group = this.group();
    const used = this.store.usedIdeaIds();
    return this.searchable()
      .filter(
        ({ idea, text }) =>
          (!group || (group === 'mine' ? idea.origin !== 'seed' : idea.group === group)) &&
          (!this.format() || idea.format === this.format()) &&
          (!this.unusedOnly() || !used.has(idea.id)) &&
          (!q || text.includes(q)),
      )
      .map((x) => x.idea);
  });

  protected random() {
    const used = this.store.usedIdeaIds();
    const left = this.store.ideas().filter((x) => x.origin === 'seed' && !used.has(x.id));
    const pick = left[Math.floor(Math.random() * left.length)];
    if (!pick) return this.toast.show('Bạn đã dùng hết kho ý tưởng');
    this.reset();
    this.query.set(pick.animal);
  }

  protected setField(field: keyof typeof EMPTY_FORM, value: string) {
    this.form.update((f) => ({ ...f, [field]: value }));
  }

  protected async save(event: Event, box: HTMLDetailsElement) {
    event.preventDefault();
    const { hook, animal, fact, group, sources } = this.form();
    if (!hook.trim() || !animal.trim()) return;
    const saved = await this.store.addIdea({
      hook,
      animal,
      fact,
      group,
      sourceUrls: sources.split(/\s+/).filter(Boolean).slice(0, 10),
    });
    if (!saved) return;
    this.form.set(EMPTY_FORM);
    box.open = false;
    this.showMine();
    this.toast.show('Đã lưu ý tưởng');
  }

  protected async findNew() {
    const result = await this.assistant.ask(
      { task: 'ideas', topic: this.topic().trim() },
      'Claude đang tìm ý tưởng và nguồn…',
    );
    if (!result?.ideas) return;
    if (!result.ideas.length)
      return this.toast.show('Không có ý nào kèm nguồn, thử chủ đề khác nhé');
    this.store.addIdeas(result.ideas);
    this.showMine();
    this.toast.show(`Thêm ${result.ideas.length} ý tưởng, nhớ kiểm tra nguồn`);
  }

  protected async remove(idea: Idea) {
    if (await this.store.deleteIdea(idea.id))
      this.toast.show('Đã xóa ý tưởng', 'Hoàn tác', () => this.store.restoreIdea(idea.id));
  }

  private showMine() {
    this.reset();
    this.group.set('mine');
  }

  private reset() {
    this.query.set('');
    this.group.set('');
    this.format.set('');
    this.unusedOnly.set(false);
  }
}
