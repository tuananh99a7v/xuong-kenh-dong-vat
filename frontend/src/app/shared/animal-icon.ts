import { Component, computed, input } from '@angular/core';
import { GROUPS } from '../core/catalog';

@Component({
  selector: 'app-animal-icon',
  host: { class: 'ico', 'aria-hidden': 'true' },
  template: `<svg><use [attr.href]="href()" /></svg>`,
})
export class AnimalIcon {
  readonly group = input.required<string>();
  protected readonly href = computed(
    () => `icons.svg#${this.group() in GROUPS ? this.group() : 'thu'}`,
  );
}
