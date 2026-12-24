import { Component, input } from '@angular/core';
import { SourceRef } from '../core/models';

@Component({
  selector: 'app-source-list',
  template: `
    @if (sources().length) {
      <p><b>Nguồn:</b></p>
      <ul>
        @for (s of sources(); track $index) {
          <li>
            <a [href]="s.url" target="_blank" rel="noopener">{{ s.name || s.url }}</a>
          </li>
        }
      </ul>
    } @else {
      <p class="mute">Chưa có nguồn.</p>
    }
  `,
})
export class SourceList {
  readonly sources = input.required<SourceRef[]>();
}
