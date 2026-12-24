import { Component, input } from '@angular/core';
import { FOOTAGE_SITES } from '../core/catalog';

@Component({
  selector: 'app-footage-links',
  template: `
    @if (keyword().trim(); as k) {
      <div class="row foot">
        @for (site of sites; track site.name) {
          <a class="btn ghost" [href]="site.url(k)" target="_blank" rel="noopener">{{
            site.name
          }}</a>
        }
      </div>
    }
  `,
})
export class FootageLinks {
  readonly keyword = input.required<string>();
  protected readonly sites = FOOTAGE_SITES;
}
