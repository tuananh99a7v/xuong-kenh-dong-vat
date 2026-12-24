import { Component, computed, input, output } from '@angular/core';
import { FORMATS } from '../core/catalog';
import { Idea } from '../core/models';
import { AnimalIcon } from './animal-icon';
import { SourceList } from './source-list';

@Component({
  selector: 'app-idea-card',
  imports: [AnimalIcon, SourceList],
  template: `
    @let i = idea();
    <article class="card idea">
      <div class="row head">
        <app-animal-icon [group]="i.group" />
        <div>
          <h3>{{ i.hook }}</h3>
          <p class="small mute" style="margin-top: 2px">{{ meta() }}</p>
        </div>
      </div>
      @if (!i.isChecked) {
        <div class="warn" style="margin-top: 10px">
          <b>Claude tìm, bạn chưa kiểm tra</b>Mở nguồn đọc lại rồi mới quay.
          <div class="row">
            <button type="button" (click)="check.emit()">Đã kiểm tra nguồn</button>
          </div>
        </div>
      }
      @if (i.isBreaking) {
        <div class="warn small" style="margin-top: 10px">
          Tin rất mới (23/12/2026), kiểm tra lại trước khi đăng.
        </div>
      }
      <p>{{ i.fact }}</p>
      <details>
        <summary>
          {{ i.origin === 'seed' ? 'Dễ nói sai, cách quay, nguồn' : 'Ghi chú và nguồn' }}
        </summary>
        @if (i.caution) {
          <p><b>Dễ nói sai:</b> {{ i.caution }}</p>
        }
        @if (i.angle) {
          <p><b>Cách quay:</b> {{ i.angle }}</p>
        }
        <app-source-list [sources]="i.sources" />
      </details>
      <div class="row">
        <button type="button" class="pri" (click)="make.emit()">
          {{ used() ? 'Làm thêm bản nữa' : 'Làm video này' }}
        </button>
        @if (i.origin !== 'seed') {
          <button type="button" class="ghost" (click)="remove.emit()">Xóa</button>
        }
      </div>
    </article>
  `,
})
export class IdeaCard {
  readonly idea = input.required<Idea>();
  readonly used = input(false);
  readonly hasScript = input(false);
  readonly make = output();
  readonly check = output();
  readonly remove = output();

  protected readonly meta = computed(() =>
    [
      this.idea().animal,
      FORMATS[this.idea().format],
      this.hasScript() ? 'có kịch bản' : '',
      this.used() ? 'đã vào kế hoạch' : '',
    ]
      .filter(Boolean)
      .join(' · '),
  );
}
